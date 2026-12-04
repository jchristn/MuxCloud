namespace Test.Shared.RouteCoverage
{
    using System;
    using System.Collections.Generic;
    using System.Linq;
    using System.Net;
    using System.Net.Http;
    using System.Threading;
    using System.Threading.Tasks;
    using MuxCloud.Core.Authorization;
    using MuxCloud.Core.Models;
    using MuxCloud.Core.Requests;
    using MuxCloud.Core.Responses;

    /// <summary>
    /// Two tenants for the route coverage gate. The caller owns the team tenant "Beta", which also has an
    /// administrator, a member, and a viewer. The other tenant, the team tenant "Alpha", belongs to another user and
    /// holds one of every tenant record: a machine, a credential, a device, a pending invitation to a third address, an
    /// audit record, a request-history entry, and the owner's session.
    /// Thread safety: build once per test, then read only.
    /// </summary>
    public sealed class RouteCoverageWorld
    {
        #region Public-Members

        /// <summary>
        /// Password of every user in the world.
        /// </summary>
        public string Password { get; } = "route coverage 123";

        /// <summary>
        /// The caller's email (the owner of the caller's tenant).
        /// </summary>
        public string CallerEmail { get; } = "ben@example.com";

        /// <summary>
        /// The caller's tenant.
        /// </summary>
        public string TenantId { get; private set; } = String.Empty;

        /// <summary>
        /// The caller's access token, in the caller's tenant.
        /// </summary>
        public string CallerToken { get; private set; } = String.Empty;

        /// <summary>
        /// Access tokens of the caller's tenant members, by built-in role name (owner, admin, member, viewer).
        /// </summary>
        public IReadOnlyDictionary<string, string> RoleTokens
        {
            get { return _RoleTokens; }
        }

        /// <summary>
        /// An API key credential of the caller in the caller's tenant.
        /// </summary>
        public CredentialCreatedResponse CallerCredential { get; private set; } = new CredentialCreatedResponse();

        /// <summary>
        /// The other tenant.
        /// </summary>
        public string OtherTenantId { get; private set; } = String.Empty;

        /// <summary>
        /// The other tenant's owner.
        /// </summary>
        public string OtherUserId { get; private set; } = String.Empty;

        /// <summary>
        /// The other tenant owner's access token, in the other tenant.
        /// </summary>
        public string OtherToken { get; private set; } = String.Empty;

        /// <summary>
        /// Every record of the other tenant, by kind.
        /// </summary>
        public IReadOnlyDictionary<WorldResourceEnum, string> OtherRecords
        {
            get { return _Other; }
        }

        #endregion

        #region Private-Members

        private const string _Ann = "ann@example.com";
        private const string _Zed = "zed@example.com";
        private readonly Dictionary<string, string> _RoleTokens = new Dictionary<string, string>(StringComparer.Ordinal);
        private readonly Dictionary<WorldResourceEnum, string> _Other = new Dictionary<WorldResourceEnum, string>();

        #endregion

        #region Constructors-and-Factories

        private RouteCoverageWorld()
        {
        }

        /// <summary>
        /// Build the world on a running server.
        /// </summary>
        /// <param name="f">Server.</param>
        /// <param name="token">Cancellation token.</param>
        /// <returns>World.</returns>
        /// <exception cref="ArgumentNullException">f is null.</exception>
        /// <exception cref="TestAssertionException">A setup request failed.</exception>
        public static async Task<RouteCoverageWorld> CreateAsync(ServerFixture f, CancellationToken token)
        {
            ArgumentNullException.ThrowIfNull(f);
            RouteCoverageWorld w = new RouteCoverageWorld();
            await w.BuildOtherTenantAsync(f, token).ConfigureAwait(false);
            await w.BuildCallerTenantAsync(f, token).ConfigureAwait(false);
            return w;
        }

        #endregion

        #region Public-Methods

        /// <summary>
        /// The id a probe puts in a path or query.
        /// </summary>
        /// <param name="resource">Record.</param>
        /// <returns>Id.</returns>
        public string Resolve(WorldResourceEnum resource)
        {
            if (resource == WorldResourceEnum.OwnTenant) return TenantId;
            return _Other[resource];
        }

        /// <summary>
        /// Whether text mentions any record of the other tenant (ids, and the owner's email).
        /// </summary>
        /// <param name="text">Text.</param>
        /// <returns>The first record mentioned, or null.</returns>
        public string? MentionsOther(string text)
        {
            if (text == null) return null;
            foreach (KeyValuePair<WorldResourceEnum, string> record in _Other.Where(p => p.Key != WorldResourceEnum.OtherAuditEventType))
            {
                if (text.Contains(record.Value, StringComparison.Ordinal)) return record.Key + " (" + record.Value + ")";
            }

            return text.Contains(_Ann, StringComparison.OrdinalIgnoreCase) ? "the other owner's email" : null;
        }

        #endregion

        #region Private-Methods

        private async Task BuildOtherTenantAsync(ServerFixture f, CancellationToken token)
        {
            await f.CreateVerifiedUserAsync(_Ann, Password, token).ConfigureAwait(false);
            TenantDto alpha;
            using (HttpClient home = f.BearerClient((await f.MobileLoginAsync(_Ann, Password, token).ConfigureAwait(false)).AccessToken)) alpha = await TenancyFlows.CreateTeamAsync(home, "Alpha", token).ConfigureAwait(false);
            OtherTenantId = alpha.TenantId;
            _Other[WorldResourceEnum.OtherTenant] = alpha.TenantId;
            LoginResponse ann = await f.MobileLoginAsync(_Ann, Password, token, alpha.TenantId).ConfigureAwait(false);
            OtherToken = ann.AccessToken!;
            OtherUserId = ann.User.Id;
            _Other[WorldResourceEnum.OtherUser] = ann.User.Id;
            _Other[WorldResourceEnum.OtherSession] = ann.SessionId;
            _Other[WorldResourceEnum.OtherMachine] = (await f.EnrollAsync(_Ann, Password, "alpha-box", token, alpha.TenantId).ConfigureAwait(false)).MachineId;
            using (HttpClient a = f.BearerClient(OtherToken))
            {
                HttpResponseMessage credential = await a.PostAsync("/v3.0/api/account/credentials", ServerFixture.Json(new CredentialCreateRequest { Name = "alpha-ci" }), token).ConfigureAwait(false);
                TestAssert.Equal(HttpStatusCode.Created, credential.StatusCode, "other tenant credential");
                _Other[WorldResourceEnum.OtherCredential] = (await ServerFixture.ReadAsync<CredentialCreatedResponse>(credential, token).ConfigureAwait(false)).Credential.Id;
                HttpResponseMessage device = await a.PostAsync("/v3.0/api/devices", ServerFixture.Json(new DeviceRegisterRequest { ExpoPushToken = "ExponentPushToken[alpha]", Platform = "ios", Name = "alpha phone" }), token).ConfigureAwait(false);
                TestAssert.Equal(HttpStatusCode.Created, device.StatusCode, "other tenant device");
                _Other[WorldResourceEnum.OtherDevice] = (await ServerFixture.ReadAsync<DeviceDto>(device, token).ConfigureAwait(false)).Id;
                _Other[WorldResourceEnum.OtherInvitation] = (await TenancyFlows.InviteAsync(a, alpha.TenantId, _Zed, RoleNames.Member, token).ConfigureAwait(false)).Id;
            }

            PagedResult<AuditRecord> audit = await f.Server.Database.Audit.EnumerateAsync(new AuditFilter { TenantId = alpha.TenantId }, new ListQuery(), token).ConfigureAwait(false);
            TestAssert.True(audit.Items.Count > 0, "the other tenant has audit records");
            _Other[WorldResourceEnum.OtherAuditRecord] = audit.Items[0].Id;
            _Other[WorldResourceEnum.OtherAuditEventType] = audit.Items[0].EventType;
            RequestHistoryFilter history = new RequestHistoryFilter { TenantId = alpha.TenantId };
            TestAssert.True(await TestWait.UntilAsync(() => f.Server.Database.RequestHistory.EnumerateAsync(history, new ListQuery(), token).Result.Items.Count > 0, token).ConfigureAwait(false), "the other tenant has request history");
            _Other[WorldResourceEnum.OtherRequest] = (await f.Server.Database.RequestHistory.EnumerateAsync(history, new ListQuery(), token).ConfigureAwait(false)).Items[0].Id;
        }

        private async Task BuildCallerTenantAsync(ServerFixture f, CancellationToken token)
        {
            await f.CreateVerifiedUserAsync(CallerEmail, Password, token).ConfigureAwait(false);
            TenantDto beta;
            using (HttpClient home = f.BearerClient((await f.MobileLoginAsync(CallerEmail, Password, token).ConfigureAwait(false)).AccessToken)) beta = await TenancyFlows.CreateTeamAsync(home, "Beta", token).ConfigureAwait(false);
            TenantId = beta.TenantId;
            CallerToken = (await f.MobileLoginAsync(CallerEmail, Password, token, beta.TenantId).ConfigureAwait(false)).AccessToken!;
            _RoleTokens[RoleNames.Owner] = CallerToken;
            using (HttpClient b = f.BearerClient(CallerToken))
            {
                foreach (string role in new[] { RoleNames.Admin, RoleNames.Member, RoleNames.Viewer })
                {
                    string email = role + "@example.com";
                    await f.CreateVerifiedUserAsync(email, Password, token).ConfigureAwait(false);
                    _RoleTokens[role] = (await TenancyFlows.JoinAsync(f, b, beta.TenantId, email, Password, role, token).ConfigureAwait(false)).AccessToken!;
                }

                HttpResponseMessage credential = await b.PostAsync("/v3.0/api/account/credentials", ServerFixture.Json(new CredentialCreateRequest { Name = "beta-ci" }), token).ConfigureAwait(false);
                TestAssert.Equal(HttpStatusCode.Created, credential.StatusCode, "caller credential");
                CallerCredential = await ServerFixture.ReadAsync<CredentialCreatedResponse>(credential, token).ConfigureAwait(false);
            }
        }

        #endregion
    }
}
