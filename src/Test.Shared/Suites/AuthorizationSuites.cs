namespace Test.Shared.Suites
{
    using System;
    using System.Collections.Generic;
    using System.IO;
    using System.Linq;
    using System.Net;
    using System.Net.Http;
    using System.Reflection;
    using System.Text.RegularExpressions;
    using System.Threading;
    using System.Threading.Tasks;
    using MuxCloud.Core.Authorization;
    using MuxCloud.Core.Models;
    using MuxCloud.Core.Responses;
    using MuxCloud.Core.Services;
    using MuxCloud.Protocol;
    using MuxCloud.Server.Routes;
    using Touchstone.Core;

    /// <summary>
    /// Authorization (ENDPOINT_SYNC_PLAN.md P3.8): the operation scope map covers every route, event, and tunnel message;
    /// the built-in roles; deny-first evaluation; cached effective permissions; and audited administrator bypass.
    /// </summary>
    public static class AuthorizationSuites
    {
        #region Private-Members

        private const string _Bob = "bob@example.com";
        private const string _Password = "tenant password 123";

        #endregion

        #region Public-Methods

        /// <summary>
        /// Authorization suite.
        /// </summary>
        /// <returns>Suite.</returns>
        public static TestSuiteDescriptor Authorization()
        {
            const string suite = "Authorization";
            return new TestSuiteDescriptor(suite, "Operation scopes, roles, and permission evaluation", new List<TestCaseDescriptor>
            {
                Cases.Async(suite, "ScopeMapCoversRoutes", "Every registered route has a request type whose scope names the same method and path, and every request type has a scope", async (CancellationToken token) =>
                {
                    await using (ServerFixture f = await ServerFixture.StartAsync(token).ConfigureAwait(false))
                    {
                        foreach (RouteEntry route in f.Server.Routes.All)
                        {
                            OperationScope scope = OperationScopeMap.Get(route.RequestType);
                            TestAssert.Equal(scope.Method + " " + scope.Path, route.Method.ToString().ToUpperInvariant() + " " + route.Path, route.RequestType.ToString());
                            TestAssert.Equal(scope.Access != OperationAccessEnum.Anonymous, route.Authenticated, route.RequestType + " authenticated");
                        }

                        TestAssert.True(f.Server.Routes.All.Count > 90, "routes registered");
                        TestAssert.Equal(f.Server.Routes.All.Count, f.Server.Routes.All.Select(r => r.RequestType).Distinct().Count(), "one route per request type");
                    }

                    foreach (RequestTypeEnum type in Enum.GetValues<RequestTypeEnum>()) OperationScopeMap.Get(type);
                    TestAssert.Equal(Enum.GetValues<RequestTypeEnum>().Length, OperationScopeMap.All.Count, "one scope per request type");
                    foreach (OperationScope scope in OperationScopeMap.All.Where(s => s.Access == OperationAccessEnum.Tenant || s.Access == OperationAccessEnum.System))
                    {
                        TestAssert.True(scope.Permission != null && Permissions.Descriptions.ContainsKey(scope.Permission), scope.RequestType + " names a known permission");
                    }
                }),
                Cases.Sync(suite, "ScopeMapCoversMessages", "Every tunnel message type and every event the relay publishes has a scope", () =>
                {
                    HashSet<string> tunnel = new HashSet<string>(OperationScopeMap.All.Where(s => s.Method == "TUNNEL").Select(s => s.Path), StringComparer.Ordinal);
                    foreach (FieldInfo field in typeof(TunnelMessageTypes).GetFields(BindingFlags.Public | BindingFlags.Static).Where(x => x.IsLiteral))
                    {
                        TestAssert.True(tunnel.Contains((string)field.GetRawConstantValue()!), "tunnel message " + field.Name);
                    }

                    HashSet<string> events = new HashSet<string>(OperationScopeMap.All.Where(s => s.Method == "EVENT").Select(s => s.Path), StringComparer.Ordinal);
                    Regex published = new Regex("(?:PublishMachineAsync\\([^,]+, |(?<![A-Za-z])Type = )\"([a-z]+\\.[a-z]+)\"");
                    int found = 0;
                    foreach (string file in Directory.GetFiles(RepositoryRoot.Combine("src", "MuxCloud.Server"), "*.cs", SearchOption.AllDirectories).Where(p => !p.Contains(Path.DirectorySeparatorChar + "obj" + Path.DirectorySeparatorChar, StringComparison.Ordinal)))
                    {
                        foreach (Match match in published.Matches(File.ReadAllText(file)))
                        {
                            string type = match.Groups[1].Value;
                            if (type == "server.connected") continue;
                            TestAssert.True(events.Contains(type), "event " + type + " in " + Path.GetFileName(file));
                            found++;
                        }
                    }

                    TestAssert.True(found >= 5, "published events found");
                }),
                Cases.Async(suite, "BuiltInRoles", "Each built-in role allows a superset of the one below it; only the system role holds system.admin", async (CancellationToken token) =>
                {
                    using (CoreFixture f = await CoreFixture.CreateAsync(token).ConfigureAwait(false))
                    {
                        IReadOnlyList<PermissionGrant> grants = await f.Sessions.Authorization.GrantsAsync(token).ConfigureAwait(false);
                        string[] order = new[] { "viewer", "member", "admin", "owner" };
                        for (int i = 1; i < order.Length; i++)
                        {
                            HashSet<string> lower = Allowed(order[i - 1], grants);
                            HashSet<string> upper = Allowed(order[i], grants);
                            TestAssert.True(lower.IsProperSubsetOf(upper), order[i] + " extends " + order[i - 1]);
                        }

                        TestAssert.True(Allowed("member", grants).Contains(Permissions.MachinesRelayOwn) && !Allowed("member", grants).Contains(Permissions.MachinesRelayAny), "member relays to own machines");
                        TestAssert.True(!Allowed("admin", grants).Contains(Permissions.TenantDelete) && !Allowed("admin", grants).Contains(Permissions.TenantTransfer), "admin cannot delete or transfer");
                        TestAssert.True(Allowed("owner", grants).Contains(Permissions.TenantDelete), "owner deletes");
                        TestAssert.True(order.All(r => !Allowed(r, grants).Contains(Permissions.SystemAdmin)) && Allowed("system", grants).Contains(Permissions.SystemAdmin), "system.admin only in system");
                        TestAssert.Equal(Permissions.Descriptions.Count, (await f.Db.Roles.ListPermissionsAsync(token).ConfigureAwait(false)).Count, "every permission seeded");
                    }
                }),
                Cases.Sync(suite, "DenyFirst", "A deny on any of a caller's roles wins over an allow on another", () =>
                {
                    List<PermissionGrant> grants = new List<PermissionGrant>
                    {
                        new PermissionGrant { Role = "member", Permission = Permissions.MachinesRead, Effect = "allow" },
                        new PermissionGrant { Role = "member", Permission = Permissions.MachinesEnroll, Effect = "allow" },
                        new PermissionGrant { Role = "restricted", Permission = Permissions.MachinesEnroll, Effect = "deny" }
                    };
                    EffectivePermissions both = AuthorizationService.Evaluate(new List<string> { "member", "restricted" }, grants);
                    TestAssert.True(both.Has(Permissions.MachinesRead) && !both.Has(Permissions.MachinesEnroll), "deny wins");
                    TestAssert.True(!both.Has(Permissions.TenantDelete), "unlisted is denied");
                    TestAssert.True(AuthorizationService.Evaluate(new List<string> { "member" }, grants).Has(Permissions.MachinesEnroll), "allowed without the deny");
                }),
                Cases.Async(suite, "Cached", "Effective permissions are cached until the membership or grants are invalidated", async (CancellationToken token) =>
                {
                    using (CoreFixture f = await CoreFixture.CreateAsync(token).ConfigureAwait(false))
                    {
                        User admin = (await f.Db.Users.ReadByEmailAsync(TestSettings.AdminEmail, token).ConfigureAwait(false))!;
                        AuthorizationService authz = f.Sessions.Authorization;
                        EffectivePermissions first = (await authz.GetAsync(admin.TenantId, admin.Id, token).ConfigureAwait(false))!;
                        TestAssert.Equal("owner", first.Role, "owner");
                        TenantMembership membership = (await f.Db.Memberships.ReadAsync(admin.TenantId, admin.Id, token).ConfigureAwait(false))!;
                        membership.Role = "viewer";
                        await f.Db.Memberships.UpdateAsync(membership, token).ConfigureAwait(false);
                        TestAssert.Equal("owner", (await authz.GetAsync(admin.TenantId, admin.Id, token).ConfigureAwait(false))!.Role, "served from cache");
                        authz.InvalidateMembership(admin.TenantId, admin.Id);
                        EffectivePermissions viewer = (await authz.GetAsync(admin.TenantId, admin.Id, token).ConfigureAwait(false))!;
                        TestAssert.True(viewer.Role == "viewer" && viewer.Has(Permissions.MachinesRead), "reloaded after invalidation");
                        Role role = (await f.Db.Roles.ReadRoleByNameAsync("viewer", token).ConfigureAwait(false))!;
                        Permission read = (await f.Db.Roles.ListPermissionsAsync(token).ConfigureAwait(false)).Single(p => p.Name == Permissions.MachinesRead);
                        RolePermission grant = (await f.Db.Roles.ReadGrantAsync(role.Id, read.Id, token).ConfigureAwait(false))!;
                        grant.Effect = "deny";
                        await f.Db.Roles.UpdateGrantAsync(grant, token).ConfigureAwait(false);
                        TestAssert.True((await authz.GetAsync(admin.TenantId, admin.Id, token).ConfigureAwait(false))!.Has(Permissions.MachinesRead), "grants cached");
                        authz.InvalidateGrants();
                        TestAssert.True(!(await authz.GetAsync(admin.TenantId, admin.Id, token).ConfigureAwait(false))!.Has(Permissions.MachinesRead), "grant change applies after invalidation");
                        TestAssert.True(await authz.GetAsync(admin.TenantId, "usr_nobody", token).ConfigureAwait(false) == null, "no membership, no permissions");
                    }
                }),
                Cases.Async(suite, "BypassAudited", "A system administrator reading another tenant's records is audited as authz.bypass; a member asking for another tenant is refused", async (CancellationToken token) =>
                {
                    await using (ServerFixture f = await ServerFixture.StartAsync(token).ConfigureAwait(false))
                    {
                        await f.CreateVerifiedUserAsync(_Bob, _Password, token).ConfigureAwait(false);
                        LoginResponse bob = await f.MobileLoginAsync(_Bob, _Password, token).ConfigureAwait(false);
                        LoginResponse admin = await f.MobileLoginAsync(TestSettings.AdminEmail, TestSettings.AdminPassword, token).ConfigureAwait(false);
                        using (HttpClient a = f.BearerClient(admin.AccessToken))
                        using (HttpClient b = f.BearerClient(bob.AccessToken))
                        {
                            TestAssert.Equal(HttpStatusCode.OK, (await a.GetAsync("/v3.0/api/request-history?tenantId=" + bob.Tenant!.TenantId, token).ConfigureAwait(false)).StatusCode, "administrator reads");
                            TestAssert.Equal(HttpStatusCode.Forbidden, (await b.GetAsync("/v3.0/api/request-history?tenantId=" + admin.Tenant!.TenantId, token).ConfigureAwait(false)).StatusCode, "member refused");
                            PagedResult<AuditRecord> rows = await f.Server.Database.Audit.EnumerateAsync(new AuditFilter { EventType = "authz.bypass" }, new ListQuery(), token).ConfigureAwait(false);
                            TestAssert.True(rows.Items.Any(r => r.AuthzResult == "Bypass" && r.UserId == admin.User.Id && r.ResourceId == bob.Tenant.TenantId), "bypass audited with the tenant read");
                        }
                    }
                })
            });
        }

        #endregion

        #region Private-Methods

        private static HashSet<string> Allowed(string role, IReadOnlyList<PermissionGrant> grants)
        {
            return AuthorizationService.Evaluate(new List<string> { role }, grants).Allowed;
        }

        #endregion
    }
}
