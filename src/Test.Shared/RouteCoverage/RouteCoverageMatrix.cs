namespace Test.Shared.RouteCoverage
{
    using System;
    using System.Collections.Generic;
    using System.Linq;
    using System.Net;
    using MuxCloud.Core.Authorization;
    using MuxCloud.Core.Requests;

    /// <summary>
    /// The route coverage gate's table (ENDPOINT_SYNC_PLAN.md P5.2, audit BTA-11): one entry per REST route in the
    /// OpenAPI document. A route added without an entry fails <c>RouteCoverage.EveryRouteHasCases</c>.
    /// The callers are those of <see cref="RouteCoverageWorld"/>: the caller owns a team tenant, and the other tenant
    /// belongs to someone else.
    /// Thread safety: immutable after the type initializer.
    /// </summary>
    public static class RouteCoverageMatrix
    {
        #region Public-Members

        /// <summary>
        /// Every entry, keyed by operation.
        /// </summary>
        public static IReadOnlyDictionary<RequestTypeEnum, RouteCoverageEntry> All
        {
            get { return _All; }
        }

        #endregion

        #region Private-Members

        private const string _OwnAccount = "acts only on the caller's own account, and names no record";
        private const string _OwnTenant = "creates or acts in the session's tenant, and names no record of another tenant";
        private const string _Public = "anonymous and names no tenant";
        private const string _System = "a system administrator route: it spans tenants by design, and every cross-tenant read is audited as authz.bypass (Authorization.BypassAudited); non-administrators get 403 (RouteCoverage.NonAdminSweep)";
        private static readonly Dictionary<RequestTypeEnum, RouteCoverageEntry> _All = Build();

        #endregion

        #region Private-Methods

        private static Dictionary<RequestTypeEnum, RouteCoverageEntry> Build()
        {
            List<RouteCoverageEntry> entries = new List<RouteCoverageEntry>
            {
                Public(RequestTypeEnum.HealthRead, 200, _Public),
                Public(RequestTypeEnum.AuthSignupOptions, 200, _Public),
                Public(RequestTypeEnum.AuthSignup, 400, _Public),
                Public(RequestTypeEnum.AuthVerify, 400, _Public),
                Public(RequestTypeEnum.AuthVerifyResend, 202, _Public),
                PublicProbe(RequestTypeEnum.AuthLogin, 400, WrongTenantProbe.Expect(HttpStatusCode.Forbidden, "sign in to a tenant the caller is not a member of").WithoutSession().WithBody((RouteCoverageWorld w) => new LoginRequest { Email = w.CallerEmail, Password = w.Password, Client = "mobile", TenantId = w.OtherTenantId })),
                Public(RequestTypeEnum.AuthLoginMfa, 400, _Public),
                PublicProbe(RequestTypeEnum.AuthTenant, 401, WrongTenantProbe.Expect(HttpStatusCode.Forbidden, "switch the session to a tenant the caller is not a member of").WithBody((RouteCoverageWorld w) => new TenantSelectRequest { TenantId = w.OtherTenantId, Client = "mobile" })),
                Public(RequestTypeEnum.AuthRefresh, 403, _Public),
                Own(RequestTypeEnum.AuthLogout, "ends the caller's own session"),
                Public(RequestTypeEnum.AuthPasswordForgot, 202, _Public),
                Public(RequestTypeEnum.AuthPasswordReset, 400, _Public),
                Lists(RequestTypeEnum.AuthMe, true),
                Lists(RequestTypeEnum.AuthPermissions, false),
                Lists(RequestTypeEnum.AccountRead, false),
                Own(RequestTypeEnum.AccountUpdate, _OwnAccount),
                Own(RequestTypeEnum.AccountDelete, _OwnAccount),
                Own(RequestTypeEnum.AccountPassword, _OwnAccount),
                Lists(RequestTypeEnum.AccountSessionList, true),
                Probe(RequestTypeEnum.AccountSessionRevoke, Missing("revoke another user's session", "id", WorldResourceEnum.OtherSession)),
                Lists(RequestTypeEnum.MfaStatus, false),
                Own(RequestTypeEnum.MfaEnroll, _OwnAccount),
                Own(RequestTypeEnum.MfaConfirm, _OwnAccount),
                Own(RequestTypeEnum.MfaRecoveryCodes, _OwnAccount),
                Own(RequestTypeEnum.MfaDisable, _OwnAccount),
                Own(RequestTypeEnum.CredentialCreate, _OwnTenant),
                Lists(RequestTypeEnum.CredentialList, true),
                Probe(RequestTypeEnum.CredentialRead, Missing("read another tenant's credential", "id", WorldResourceEnum.OtherCredential)),
                Probe(RequestTypeEnum.CredentialRevoke, Missing("revoke another tenant's credential", "id", WorldResourceEnum.OtherCredential)),
                Lists(RequestTypeEnum.TenantList, true),
                Own(RequestTypeEnum.TenantCreate, "creates a new tenant owned by the caller"),
                Probe(RequestTypeEnum.TenantRead, OtherTenantPath("read")),
                Probe(RequestTypeEnum.TenantUpdate, OtherTenantPath("rename")),
                Probe(RequestTypeEnum.TenantDelete, OtherTenantPath("delete")),
                Probe(RequestTypeEnum.TenantTransfer, OtherTenantPath("transfer"), Missing("transfer the caller's tenant to a user outside it", "id", WorldResourceEnum.OwnTenant).WithBody((RouteCoverageWorld w) => new TenantTransferRequest { UserId = w.OtherUserId })),
                Probe(RequestTypeEnum.TenantLeave, OtherTenantPath("leave")),
                Lists(RequestTypeEnum.MemberList, false, OtherTenantPath("list the members of")),
                Probe(RequestTypeEnum.MemberUpdate, OtherTenantPath("change a member role in"), Missing("change the role of a user outside the caller's tenant", "userId", WorldResourceEnum.OtherUser)),
                Probe(RequestTypeEnum.MemberRemove, OtherTenantPath("remove a member of"), Missing("remove a user outside the caller's tenant", "userId", WorldResourceEnum.OtherUser)),
                Probe(RequestTypeEnum.MemberPermissions, OtherTenantPath("read a member's permissions in"), Missing("read the permissions of a user outside the caller's tenant", "userId", WorldResourceEnum.OtherUser)),
                Lists(RequestTypeEnum.InvitationList, false, OtherTenantPath("list the invitations of")),
                Probe(RequestTypeEnum.InvitationCreate, OtherTenantPath("invite someone to")),
                Probe(RequestTypeEnum.InvitationRevoke, OtherTenantPath("revoke an invitation of").Path("invitationId", WorldResourceEnum.OtherInvitation), Missing("revoke another tenant's invitation through the caller's tenant", "invitationId", WorldResourceEnum.OtherInvitation)),
                Lists(RequestTypeEnum.InboxList, false),
                Probe(RequestTypeEnum.InboxAccept, Missing("accept an invitation addressed to someone else", "id", WorldResourceEnum.OtherInvitation)),
                Probe(RequestTypeEnum.InboxDecline, Missing("decline an invitation addressed to someone else", "id", WorldResourceEnum.OtherInvitation)),
                Lists(RequestTypeEnum.RoleList, false),
                Lists(RequestTypeEnum.AuditList, true, NameOtherTenant("list the audit of")),
                Probe(RequestTypeEnum.AuditRead, Missing("read another tenant's audit record", "id", WorldResourceEnum.OtherAuditRecord)),
                Probe(RequestTypeEnum.AuditDelete, Missing("delete another tenant's audit record", "id", WorldResourceEnum.OtherAuditRecord), NameOtherTenant("delete an audit record of").Path("id", WorldResourceEnum.OtherAuditRecord)),
                Probe(RequestTypeEnum.AuditDeleteByFilter, NameOtherTenant("delete the audit of"), WrongTenantProbe.Expect(HttpStatusCode.OK, "delete by an event type the other tenant also has; only the caller's tenant's records go").Query("eventType", WorldResourceEnum.OtherAuditEventType)),
                Lists(RequestTypeEnum.RequestHistoryList, true, NameOtherTenant("list the request history of")),
                Probe(RequestTypeEnum.RequestHistorySummary, NameOtherTenant("summarize the request history of").Literal("fromUtc=2020-01-01T00:00:00Z&toUtc=2100-01-01T00:00:00Z&bucketMinutes=60")),
                Probe(RequestTypeEnum.RequestHistoryRead, Missing("read another tenant's request", "id", WorldResourceEnum.OtherRequest)),
                Probe(RequestTypeEnum.RequestHistoryDelete, Missing("delete another tenant's request", "id", WorldResourceEnum.OtherRequest)),
                Probe(RequestTypeEnum.RequestHistoryDeleteByFilter, NameOtherTenant("delete the request history of"), WrongTenantProbe.Expect(HttpStatusCode.OK, "delete with no filter; only the caller's tenant's requests go")),
                Public(RequestTypeEnum.BillingPlans, 200, _Public),
                Lists(RequestTypeEnum.BillingSubscription, false),
                Lists(RequestTypeEnum.BillingEntitlements, false),
                Own(RequestTypeEnum.BillingCheckout, "acts on the session tenant's subscription"),
                Own(RequestTypeEnum.BillingPortal, "acts on the session tenant's subscription"),
                Public(RequestTypeEnum.BillingWebhook, 404, "a payment provider callback, verified by the provider's signature"),
                PublicProbe(RequestTypeEnum.MachineEnroll, 400, WrongTenantProbe.Expect(HttpStatusCode.BadRequest, "enroll a machine in a tenant the caller is not a member of").WithoutSession().Containing("NotAMember").WithBody((RouteCoverageWorld w) => new EnrollRequest { Email = w.CallerEmail, Password = w.Password, MachineName = "intruder", Fingerprint = "fp-route-coverage-intruder", TenantId = w.OtherTenantId })),
                Public(RequestTypeEnum.MachineSignOut, 401, "a machine signs itself out with its own proof"),
                Lists(RequestTypeEnum.MachineList, true),
                Probe(RequestTypeEnum.MachineSummary, WrongTenantProbe.Expect(HttpStatusCode.OK, "count machines: the other tenant's machine is not counted").Containing("\"total\":0")),
                Probe(RequestTypeEnum.MachineRead, Missing("read another tenant's machine", "id", WorldResourceEnum.OtherMachine)),
                Probe(RequestTypeEnum.MachineRename, Missing("rename another tenant's machine", "id", WorldResourceEnum.OtherMachine)),
                Probe(RequestTypeEnum.MachineDelete, Missing("delete another tenant's machine", "id", WorldResourceEnum.OtherMachine)),
                Probe(RequestTypeEnum.MachineRevoke, Missing("revoke another tenant's machine", "id", WorldResourceEnum.OtherMachine)),
                Probe(RequestTypeEnum.MachineConnections, Missing("read another tenant's machine connections", "id", WorldResourceEnum.OtherMachine)),
                Own(RequestTypeEnum.DeviceRegister, _OwnTenant),
                Lists(RequestTypeEnum.DeviceList, true),
                Probe(RequestTypeEnum.DeviceDelete, Missing("delete another tenant's device", "id", WorldResourceEnum.OtherDevice)),
                Own(RequestTypeEnum.TicketCreate, "issues an events ticket for the session's tenant; TenancyScope.EventsScoped shows the socket hears only that tenant")
            };
            foreach (OperationScope scope in OperationScopeMap.All.Where(s => s.Access == OperationAccessEnum.System && s.Path.StartsWith("/v3.0/api/", StringComparison.Ordinal)))
            {
                entries.Add(new RouteCoverageEntry(scope.RequestType, null, null, false, false, _System));
            }

            return entries.ToDictionary(e => e.RequestType);
        }

        private static RouteCoverageEntry Public(RequestTypeEnum type, int anonymousStatus, string reason)
        {
            return new RouteCoverageEntry(type, anonymousStatus, null, false, false, reason);
        }

        private static RouteCoverageEntry PublicProbe(RequestTypeEnum type, int anonymousStatus, WrongTenantProbe probe)
        {
            return new RouteCoverageEntry(type, anonymousStatus, new List<WrongTenantProbe> { probe }, false, false, null);
        }

        private static RouteCoverageEntry Own(RequestTypeEnum type, string reason)
        {
            return new RouteCoverageEntry(type, null, null, false, false, reason);
        }

        private static RouteCoverageEntry Lists(RequestTypeEnum type, bool control, params WrongTenantProbe[] probes)
        {
            return new RouteCoverageEntry(type, null, probes, true, control, null);
        }

        private static RouteCoverageEntry Probe(RequestTypeEnum type, params WrongTenantProbe[] probes)
        {
            return new RouteCoverageEntry(type, null, probes, false, false, null);
        }

        private static WrongTenantProbe Missing(string description, string parameter, WorldResourceEnum resource)
        {
            return WrongTenantProbe.Expect(HttpStatusCode.NotFound, description).Path(parameter, resource);
        }

        private static WrongTenantProbe OtherTenantPath(string verb)
        {
            return Missing(verb + " another tenant by its id", "id", WorldResourceEnum.OtherTenant);
        }

        private static WrongTenantProbe NameOtherTenant(string verb)
        {
            return WrongTenantProbe.Expect(HttpStatusCode.Forbidden, verb + " another tenant with ?tenantId").Query("tenantId", WorldResourceEnum.OtherTenant);
        }

        #endregion
    }
}
