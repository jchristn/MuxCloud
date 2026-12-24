namespace Test.Shared.Suites
{
    using System;
    using System.Collections.Generic;
    using System.Linq;
    using System.Threading;
    using System.Threading.Tasks;
    using MuxCloud.Core.Database;
    using MuxCloud.Core.Database.Mysql.Implementations;
    using MuxCloud.Core.Database.Postgresql.Implementations;
    using MuxCloud.Core.Database.Sqlite.Implementations;
    using MuxCloud.Core.Database.SqlServer.Implementations;
    using MuxCloud.Core.Exceptions;
    using MuxCloud.Core.Models;
    using MuxCloud.Core.Services;
    using Touchstone.Core;

    /// <summary>
    /// Migrations and schema hygiene on the selected engine: dialects agree, an upgrade backfills migration 3's columns, a
    /// migration whose record is missing reruns cleanly, guarded transaction statements roll back, and introduced feature
    /// keys reach existing plans.
    /// </summary>
    public static class SchemaSuites
    {
        #region Private-Members

        private static readonly DateTime _Created = new DateTime(2026, 1, 2, 3, 4, 5, DateTimeKind.Utc);
        private static readonly DateTime _Used = new DateTime(2026, 2, 3, 4, 5, 6, DateTimeKind.Utc);
        private static readonly DateTime _Later = new DateTime(2026, 3, 4, 5, 6, 7, DateTimeKind.Utc);

        #endregion

        #region Public-Methods

        /// <summary>
        /// Schema suite.
        /// </summary>
        /// <returns>Suite.</returns>
        public static TestSuiteDescriptor Schema()
        {
            const string suite = "Schema";
            return new TestSuiteDescriptor(suite, "Schema and migrations (" + TestDatabase.Provider + ")", new List<TestCaseDescriptor>
            {
                Cases.Sync(suite, "DialectsAgree", "Every engine lists the same migration versions and descriptions, numbered from 1 without gaps", () =>
                {
                    DatabaseSettings settings = new DatabaseSettings { Filename = "unused.db", Server = "127.0.0.1", DatabaseName = "unused" };
                    List<SqlDialect> dialects = new List<SqlDialect> { new SqliteDialect(settings), new PostgresqlDialect(settings), new MysqlDialect(settings), new SqlServerDialect(settings) };
                    string expected = Describe(dialects[0]);
                    foreach (SqlDialect dialect in dialects) TestAssert.Equal(expected, Describe(dialect), dialect.Type + " migrations");
                    List<int> versions = dialects[0].Migrations().Select(m => m.Version).ToList();
                    TestAssert.True(versions.SequenceEqual(Enumerable.Range(1, versions.Count)), "versions are 1.." + versions.Count);
                }),
                Cases.Async(suite, "UpgradeBackfills", "Upgrading a database at the previous version backfills the new columns from existing rows", async (CancellationToken token) =>
                {
                    DatabaseSettings settings = await TestDatabase.CreateAsync(token).ConfigureAwait(false);
                    int latest;
                    using (DatabaseDriverBase probe = DatabaseDriverFactory.Create(settings))
                    {
                        SqlDialect real = probe.Executor.Dialect;
                        latest = real.Migrations().Max(m => m.Version);
                        using (PartialMigrationDriver old = new PartialMigrationDriver(new TruncatedDialect(real, 2)))
                        {
                            await old.InitializeAsync(token).ConfigureAwait(false);
                            await SeedVersion2RowsAsync(old.Executor, token).ConfigureAwait(false);
                        }
                    }

                    using (DatabaseDriverBase db = await DatabaseDriverFactory.CreateAndInitializeAsync(settings, token).ConfigureAwait(false))
                    {
                        TestAssert.Equal(String.Join(",", Enumerable.Range(3, latest - 2)), String.Join(",", db.AppliedMigrations), "only the new migrations apply");
                        AuthSession? revoked = await db.Sessions.ReadAsync("ses_revoked", token).ConfigureAwait(false);
                        AuthSession? live = await db.Sessions.ReadAsync("ses_live", token).ConfigureAwait(false);
                        TestAssert.True(revoked != null && !revoked.Active && Near(revoked.LastUpdateUtc, _Used), "revoked session is inactive, updated when revoked");
                        TestAssert.True(live != null && live.Active && Near(live.LastUpdateUtc, _Later) && Near(live.AccessExpiresUtc, _Later), "live session is active, updated when last used");
                        TestAssert.Equal("acct_legacy", live!.AccountId, "account backfilled from the user");
                        TestAssert.Equal("Administrator", live.PrincipalType, "administrator principal");
                        TestAssert.Equal("Bearer", live.AuthScheme, "mobile sessions use bearer tokens");
                        TestAssert.Equal("Cookie", revoked!.AuthScheme, "web sessions use cookies");
                        TestAssert.True(!live.IsProtected, "sessions are not protected");
                        OneTimeToken? used = await db.OneTimeTokens.ReadByHashAsync("hash-used", token).ConfigureAwait(false);
                        TestAssert.True(used != null && !used.Active && Near(used.LastUpdateUtc, _Used), "used token is inactive");
                        Machine? machine = await db.Machines.ReadAsync("mch_legacy", token).ConfigureAwait(false);
                        TestAssert.True(machine != null && !machine.Active && !machine.IsProtected, "revoked machine is inactive");
                        Plan? plan = await db.Plans.ReadAsync("pln_legacy", token).ConfigureAwait(false);
                        PlanFeature feature = plan!.Features.Single();
                        TestAssert.True(feature.Active && Near(feature.CreatedUtc, _Created) && Near(feature.LastUpdateUtc, _Created), "plan feature takes the plan's creation time");
                        EntitlementOverride item = (await db.EntitlementOverrides.EnumerateForAccountAsync("acct_legacy", token).ConfigureAwait(false)).Single();
                        TestAssert.True(item.Active && Near(item.LastUpdateUtc, _Created), "override updated when created");
                        AuditRecord record = (await db.Audit.EnumerateAsync(new AuditFilter { EventType = "legacy" }, new ListQuery(), token).ConfigureAwait(false)).Items.Single();
                        TestAssert.True(record.StatusCode == 0 && record.Method.Length == 0 && record.CorrelationId.Length == 0, "audit rows gain empty columns");
                        TenantMembership? owner = await db.Memberships.ReadAsync("ten_legacy", "usr_legacy", token).ConfigureAwait(false);
                        TestAssert.True(owner != null && owner.Role == "owner" && owner.Active && owner.Id == "tmb_legacy", "each user owns their personal tenant");
                        TestAssert.True((await db.Tenants.ReadAsync("ten_legacy", token).ConfigureAwait(false))!.IsPersonal, "a user's tenant becomes personal");
                        TestAssert.Equal("usr_legacy", machine!.EnrolledByUserId, "machines record who enrolled them");
                        User? user = await db.Users.ReadAsync("usr_legacy", token).ConfigureAwait(false);
                        TestAssert.True(!user!.MfaEnabled, "users start without MFA");
                        TestAssert.Equal("203.0.113.7", user.SignupIp, "signup address backfilled from the audit log");
                    }

                    TestDatabase.ReleasePools();
                }),
                Cases.Async(suite, "UnrecordedMigrationReruns", "A migration that ran but was not recorded (an interrupted Mysql run) applies again without error", async (CancellationToken token) =>
                {
                    DatabaseSettings settings = await TestDatabase.CreateAsync(token).ConfigureAwait(false);
                    int latest;
                    using (DatabaseDriverBase first = await DatabaseDriverFactory.CreateAndInitializeAsync(settings, token).ConfigureAwait(false))
                    {
                        latest = first.AppliedMigrations.Max();
                        await first.Executor.ExecuteAsync("DELETE FROM schema_migrations WHERE version = @v", new SqlParameters().Add("v", latest), token).ConfigureAwait(false);
                    }

                    using (DatabaseDriverBase second = await DatabaseDriverFactory.CreateAndInitializeAsync(settings, token).ConfigureAwait(false))
                    {
                        TestAssert.Equal(latest.ToString(System.Globalization.CultureInfo.InvariantCulture), String.Join(",", second.AppliedMigrations), "the unrecorded migration reran");
                        AuthSession session = await second.Sessions.CreateAsync(new AuthSession { TenantId = "t", UserId = "u", RefreshTokenHash = "h", RefreshExpiresUtc = DateTime.UtcNow.AddDays(1) }, token).ConfigureAwait(false);
                        TestAssert.True((await second.Sessions.ReadAsync(session.Id, token).ConfigureAwait(false))!.Active, "schema usable after the rerun");
                    }

                    TestDatabase.ReleasePools();
                }),
                Cases.Async(suite, "GuardedStatementRollsBack", "A guarded statement that affects too few rows rolls the whole transaction back", async (CancellationToken token) =>
                {
                    using (DatabaseDriverBase db = await TestDatabase.CreateDriverAsync(token).ConfigureAwait(false))
                    {
                        AuditRecord counter = await db.Audit.CreateAsync(new AuditRecord { EventType = "counter", Message = "1" }, token).ConfigureAwait(false);
                        List<SqlStatement> advance = CompareAndSet(counter.Id, "1", "2", "first");
                        TestAssert.Equal(2, await db.Executor.ExecuteTransactionAsync(advance, token).ConfigureAwait(false), "guard satisfied, both rows");
                        ConcurrencyConflictException? conflict = null;
                        try
                        {
                            await db.Executor.ExecuteTransactionAsync(CompareAndSet(counter.Id, "1", "3", "stale"), token).ConfigureAwait(false);
                        }
                        catch (ConcurrencyConflictException e)
                        {
                            conflict = e;
                        }

                        TestAssert.True(conflict != null && conflict.StatementIndex == 1 && conflict.RequiredRows == 1 && conflict.AffectedRows == 0, "stale compare-and-set conflicts");
                        PagedResult<AuditRecord> marks = await db.Audit.EnumerateAsync(new AuditFilter { EventType = "mark" }, new ListQuery(), token).ConfigureAwait(false);
                        TestAssert.Equal("first", marks.Items.Single().Message, "the stale transaction's first statement was rolled back");
                        long value = await db.Executor.ScalarAsync("SELECT COUNT(*) FROM audit_records WHERE id = @id AND message = @m", new SqlParameters().Add("id", counter.Id).Add("m", "2"), token).ConfigureAwait(false);
                        TestAssert.Equal(1L, value, "counter kept the winning value");
                    }

                    TestDatabase.ReleasePools();
                }),
                Cases.Async(suite, "FeatureKeysSeeded", "An introduced feature key reaches plans not edited since its migration, once", async (CancellationToken token) =>
                {
                    using (DatabaseDriverBase db = await TestDatabase.CreateDriverAsync(token).ConfigureAwait(false))
                    {
                        int latest = db.AppliedMigrations.Max();
                        Plan untouched = await db.Plans.CreateAsync(new Plan { Code = "old", Name = "Old", LastUpdateUtc = DateTime.UtcNow.AddDays(-30) }, token).ConfigureAwait(false);
                        Plan edited = await db.Plans.CreateAsync(new Plan { Code = "edited", Name = "Edited", LastUpdateUtc = DateTime.UtcNow.AddDays(1) }, token).ConfigureAwait(false);
                        List<FeatureKeyIntroduction> keys = new List<FeatureKeyIntroduction> { new FeatureKeyIntroduction("test.feature", latest, 5) };
                        TestAssert.Equal(1, await DatabaseSeeder.SeedFeatureKeysAsync(db, keys, null, token).ConfigureAwait(false), "one plan gained the key");
                        TestAssert.Equal(0, await DatabaseSeeder.SeedFeatureKeysAsync(db, keys, null, token).ConfigureAwait(false), "second run adds nothing");
                        PlanFeature added = (await db.Plans.ReadAsync(untouched.Id, token).ConfigureAwait(false))!.Features.Single();
                        TestAssert.True(added.FeatureKey == "test.feature" && added.LimitValue == 5, "key and limit");
                        TestAssert.Equal(0, (await db.Plans.ReadAsync(edited.Id, token).ConfigureAwait(false))!.Features.Count, "an edited plan keeps its features");
                        List<FeatureKeyIntroduction> future = new List<FeatureKeyIntroduction> { new FeatureKeyIntroduction("test.future", latest + 1, null) };
                        TestAssert.Equal(0, await DatabaseSeeder.SeedFeatureKeysAsync(db, future, null, token).ConfigureAwait(false), "a migration not applied seeds nothing");
                    }

                    TestDatabase.ReleasePools();
                })
            });
        }

        #endregion

        #region Private-Methods

        private static string Describe(SqlDialect dialect)
        {
            return String.Join(";", dialect.Migrations().Select(m => m.Version + "=" + m.Description));
        }

        private static bool Near(DateTime actual, DateTime expected)
        {
            return Math.Abs((actual - expected).TotalSeconds) < 1;
        }

        private static List<SqlStatement> CompareAndSet(string id, string expected, string next, string mark)
        {
            AuditRecord markRecord = new AuditRecord { EventType = "mark", Message = mark };
            return new List<SqlStatement>
            {
                new SqlStatement(MuxCloud.Core.Database.Implementations.Rows.AuditRecordRow.Insert, MuxCloud.Core.Database.Implementations.Rows.AuditRecordRow.Parameters(markRecord)),
                new SqlStatement("UPDATE audit_records SET message = @next WHERE id = @id AND message = @expected", new SqlParameters().Add("next", next).Add("id", id).Add("expected", expected), 1)
            };
        }

        private static async Task SeedVersion2RowsAsync(DatabaseExecutor db, CancellationToken token)
        {
            await InsertAsync(db, "tenants", new Dictionary<string, object?>
            {
                ["id"] = "ten_legacy", ["account_id"] = "acct_legacy", ["name"] = "Legacy", ["active"] = true, ["is_protected"] = false, ["created_utc"] = _Created, ["last_update_utc"] = _Created
            }, token).ConfigureAwait(false);
            await InsertAsync(db, "users", new Dictionary<string, object?>
            {
                ["id"] = "usr_legacy", ["tenant_id"] = "ten_legacy", ["account_id"] = "acct_legacy", ["email"] = "old@example.com", ["email_normalized"] = "old@example.com",
                ["first_name"] = "Old", ["last_name"] = "Timer", ["password_hash"] = "h", ["password_salt"] = "s", ["password_algorithm"] = "a", ["password_iterations"] = 1,
                ["email_verified_utc"] = _Created, ["terms_version"] = "1", ["terms_accepted_utc"] = _Created, ["is_admin"] = true, ["is_tenant_admin"] = true,
                ["active"] = true, ["is_protected"] = false, ["last_login_utc"] = null, ["created_utc"] = _Created, ["last_update_utc"] = _Created
            }, token).ConfigureAwait(false);
            await InsertAsync(db, "auth_sessions", Session("ses_revoked", "web", "h1", _Used), token).ConfigureAwait(false);
            await InsertAsync(db, "auth_sessions", Session("ses_live", "mobile", "h2", null), token).ConfigureAwait(false);
            await InsertAsync(db, "one_time_tokens", new Dictionary<string, object?>
            {
                ["id"] = "ott_used", ["tenant_id"] = "ten_legacy", ["user_id"] = "usr_legacy", ["purpose"] = 1, ["token_hash"] = "hash-used",
                ["expires_utc"] = _Later, ["used_utc"] = _Used, ["created_utc"] = _Created
            }, token).ConfigureAwait(false);
            await InsertAsync(db, "machines", new Dictionary<string, object?>
            {
                ["id"] = "mch_legacy", ["tenant_id"] = "ten_legacy", ["user_id"] = "usr_legacy", ["name"] = "old", ["hostname"] = "old", ["os"] = "os", ["fingerprint"] = "fp-legacy",
                ["mux_version"] = "2.1.0", ["protocol_version"] = 2, ["secret_encrypted"] = String.Empty, ["secret_last4"] = "abcd", ["last_seen_utc"] = null,
                ["last_connected_utc"] = null, ["last_disconnected_utc"] = null, ["active_runs"] = 0, ["awaiting_approval"] = 0, ["remote_tool_approval"] = false,
                ["revoked_utc"] = _Used, ["created_utc"] = _Created, ["last_update_utc"] = _Used
            }, token).ConfigureAwait(false);
            await InsertAsync(db, "plans", new Dictionary<string, object?>
            {
                ["id"] = "pln_legacy", ["code"] = "legacy", ["name"] = "Legacy", ["price_cents"] = 0L, ["currency"] = "usd", ["billing_interval"] = "month",
                ["active"] = true, ["is_public"] = false, ["created_utc"] = _Created, ["last_update_utc"] = _Created
            }, token).ConfigureAwait(false);
            await InsertAsync(db, "plan_features", new Dictionary<string, object?> { ["id"] = "pfe_legacy", ["plan_id"] = "pln_legacy", ["feature_key"] = "web.access", ["limit_value"] = null }, token).ConfigureAwait(false);
            await InsertAsync(db, "entitlement_overrides", new Dictionary<string, object?>
            {
                ["id"] = "ovr_legacy", ["account_id"] = "acct_legacy", ["feature_key"] = "web.access", ["limit_value"] = null, ["reason"] = "r", ["expires_utc"] = null, ["created_utc"] = _Created
            }, token).ConfigureAwait(false);
            await InsertAsync(db, "audit_records", new Dictionary<string, object?>
            {
                ["id"] = "aud_legacy", ["tenant_id"] = "ten_legacy", ["user_id"] = "usr_legacy", ["event_type"] = "legacy", ["result"] = "success", ["reason"] = String.Empty,
                ["resource_type"] = String.Empty, ["resource_id"] = String.Empty, ["source_ip"] = String.Empty, ["user_agent"] = String.Empty, ["request_id"] = String.Empty,
                ["message"] = String.Empty, ["created_utc"] = _Created
            }, token).ConfigureAwait(false);
            await InsertAsync(db, "audit_records", new Dictionary<string, object?>
            {
                ["id"] = "aud_signup", ["tenant_id"] = "ten_legacy", ["user_id"] = "usr_legacy", ["event_type"] = "auth.signup", ["result"] = "success", ["reason"] = String.Empty,
                ["resource_type"] = "user", ["resource_id"] = "usr_legacy", ["source_ip"] = "203.0.113.7", ["user_agent"] = String.Empty, ["request_id"] = String.Empty,
                ["message"] = String.Empty, ["created_utc"] = _Created
            }, token).ConfigureAwait(false);
        }

        private static Dictionary<string, object?> Session(string id, string client, string hash, DateTime? revoked)
        {
            return new Dictionary<string, object?>
            {
                ["id"] = id, ["tenant_id"] = "ten_legacy", ["user_id"] = "usr_legacy", ["client"] = client, ["device_name"] = String.Empty, ["source_ip"] = String.Empty,
                ["user_agent"] = String.Empty, ["refresh_token_hash"] = hash, ["previous_refresh_token_hash"] = String.Empty, ["refresh_expires_utc"] = _Later.AddDays(30),
                ["last_used_utc"] = _Later, ["revoked_utc"] = revoked, ["revocation_reason"] = String.Empty, ["created_utc"] = _Created
            };
        }

        private static Task<int> InsertAsync(DatabaseExecutor db, string table, Dictionary<string, object?> values, CancellationToken token)
        {
            SqlParameters p = new SqlParameters();
            foreach (KeyValuePair<string, object?> pair in values) p.Add(pair.Key, pair.Value);
            string sql = "INSERT INTO " + table + " (" + String.Join(", ", values.Keys) + ") VALUES (" + String.Join(", ", values.Keys.Select(k => "@" + k)) + ")";
            return db.ExecuteAsync(sql, p, token);
        }

        #endregion
    }
}
