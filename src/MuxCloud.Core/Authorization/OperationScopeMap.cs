namespace MuxCloud.Core.Authorization
{
    using System.Collections.Generic;

    /// <summary>
    /// The operation-scope map: method, path, access, and permission for every <see cref="RequestTypeEnum"/>. Routes are
    /// registered from it, and the route wrapper enforces it, so a route cannot exist without a scope.
    /// Thread safety: immutable after the type initializer; safe to share.
    /// </summary>
    public static class OperationScopeMap
    {
        #region Public-Members

        /// <summary>
        /// Every operation's scope, in declaration order.
        /// </summary>
        public static IReadOnlyList<OperationScope> All
        {
            get { return _All; }
        }

        #endregion

        #region Private-Members

        private static readonly List<OperationScope> _All = new List<OperationScope>();
        private static readonly Dictionary<RequestTypeEnum, OperationScope> _ByType = new Dictionary<RequestTypeEnum, OperationScope>();

        #endregion

        #region Constructors-and-Factories

        static OperationScopeMap()
        {
            Add(RequestTypeEnum.HealthRead, "GET", "/v3.0/api/health", OperationAccessEnum.Anonymous, null, false);
            Add(RequestTypeEnum.AuthSignupOptions, "GET", "/v3.0/api/auth/signup", OperationAccessEnum.Anonymous, null, false);
            Add(RequestTypeEnum.AuthSignup, "POST", "/v3.0/api/auth/signup", OperationAccessEnum.Anonymous, null, false);
            Add(RequestTypeEnum.AuthVerify, "POST", "/v3.0/api/auth/verify", OperationAccessEnum.Anonymous, null, false);
            Add(RequestTypeEnum.AuthVerifyResend, "POST", "/v3.0/api/auth/verify/resend", OperationAccessEnum.Anonymous, null, false);
            Add(RequestTypeEnum.AuthLogin, "POST", "/v3.0/api/auth/login", OperationAccessEnum.Anonymous, null, false);
            Add(RequestTypeEnum.AuthLoginMfa, "POST", "/v3.0/api/auth/login/mfa", OperationAccessEnum.Anonymous, null, false);
            Add(RequestTypeEnum.AuthTenant, "POST", "/v3.0/api/auth/tenant", OperationAccessEnum.Anonymous, null, false);
            Add(RequestTypeEnum.AuthRefresh, "POST", "/v3.0/api/auth/refresh", OperationAccessEnum.Anonymous, null, false);
            Add(RequestTypeEnum.AuthLogout, "POST", "/v3.0/api/auth/logout", OperationAccessEnum.Authenticated, null, true);
            Add(RequestTypeEnum.AuthPasswordForgot, "POST", "/v3.0/api/auth/password/forgot", OperationAccessEnum.Anonymous, null, false);
            Add(RequestTypeEnum.AuthPasswordReset, "POST", "/v3.0/api/auth/password/reset", OperationAccessEnum.Anonymous, null, false);
            Add(RequestTypeEnum.AuthMe, "GET", "/v3.0/api/auth/me", OperationAccessEnum.Authenticated, null, false);
            Add(RequestTypeEnum.AuthPermissions, "GET", "/v3.0/api/auth/permissions", OperationAccessEnum.Authenticated, null, false);
            Add(RequestTypeEnum.AccountRead, "GET", "/v3.0/api/account", OperationAccessEnum.Authenticated, null, false);
            Add(RequestTypeEnum.AccountUpdate, "PUT", "/v3.0/api/account", OperationAccessEnum.Authenticated, null, true);
            Add(RequestTypeEnum.AccountDelete, "DELETE", "/v3.0/api/account", OperationAccessEnum.Authenticated, null, true);
            Add(RequestTypeEnum.AccountPassword, "POST", "/v3.0/api/account/password", OperationAccessEnum.Authenticated, null, true);
            Add(RequestTypeEnum.AccountSessionList, "GET", "/v3.0/api/account/sessions", OperationAccessEnum.Authenticated, null, true);
            Add(RequestTypeEnum.AccountSessionRevoke, "DELETE", "/v3.0/api/account/sessions/{id}", OperationAccessEnum.Authenticated, null, true);
            Add(RequestTypeEnum.MfaStatus, "GET", "/v3.0/api/account/mfa", OperationAccessEnum.Authenticated, null, true);
            Add(RequestTypeEnum.MfaEnroll, "POST", "/v3.0/api/account/mfa/enroll", OperationAccessEnum.Authenticated, null, true);
            Add(RequestTypeEnum.MfaConfirm, "POST", "/v3.0/api/account/mfa/confirm", OperationAccessEnum.Authenticated, null, true);
            Add(RequestTypeEnum.MfaRecoveryCodes, "POST", "/v3.0/api/account/mfa/recovery-codes", OperationAccessEnum.Authenticated, null, true);
            Add(RequestTypeEnum.MfaDisable, "POST", "/v3.0/api/account/mfa/disable", OperationAccessEnum.Authenticated, null, true);
            Add(RequestTypeEnum.CredentialCreate, "POST", "/v3.0/api/account/credentials", OperationAccessEnum.Tenant, Permissions.CredentialsOwn, true);
            Add(RequestTypeEnum.CredentialList, "GET", "/v3.0/api/account/credentials", OperationAccessEnum.Tenant, Permissions.CredentialsOwn, false);
            Add(RequestTypeEnum.CredentialRead, "GET", "/v3.0/api/account/credentials/{id}", OperationAccessEnum.Tenant, Permissions.CredentialsOwn, false);
            Add(RequestTypeEnum.CredentialRevoke, "DELETE", "/v3.0/api/account/credentials/{id}", OperationAccessEnum.Tenant, Permissions.CredentialsOwn, false);
            Add(RequestTypeEnum.TenantList, "GET", "/v3.0/api/tenants", OperationAccessEnum.Authenticated, null, false);
            Add(RequestTypeEnum.TenantCreate, "POST", "/v3.0/api/tenants", OperationAccessEnum.Authenticated, null, true);
            Add(RequestTypeEnum.TenantRead, "GET", "/v3.0/api/tenants/{id}", OperationAccessEnum.Tenant, Permissions.TenantRead, false);
            Add(RequestTypeEnum.TenantUpdate, "PUT", "/v3.0/api/tenants/{id}", OperationAccessEnum.Tenant, Permissions.TenantManage, false);
            Add(RequestTypeEnum.TenantDelete, "DELETE", "/v3.0/api/tenants/{id}", OperationAccessEnum.Tenant, Permissions.TenantDelete, true);
            Add(RequestTypeEnum.TenantTransfer, "POST", "/v3.0/api/tenants/{id}/transfer", OperationAccessEnum.Tenant, Permissions.TenantTransfer, true);
            Add(RequestTypeEnum.TenantLeave, "POST", "/v3.0/api/tenants/{id}/leave", OperationAccessEnum.Tenant, Permissions.TenantRead, true);
            Add(RequestTypeEnum.MemberList, "GET", "/v3.0/api/tenants/{id}/members", OperationAccessEnum.Tenant, Permissions.MembersRead, false);
            Add(RequestTypeEnum.MemberUpdate, "PUT", "/v3.0/api/tenants/{id}/members/{userId}", OperationAccessEnum.Tenant, Permissions.MembersManage, false);
            Add(RequestTypeEnum.MemberRemove, "DELETE", "/v3.0/api/tenants/{id}/members/{userId}", OperationAccessEnum.Tenant, Permissions.MembersManage, false);
            Add(RequestTypeEnum.MemberPermissions, "GET", "/v3.0/api/tenants/{id}/members/{userId}/permissions", OperationAccessEnum.Tenant, Permissions.MembersRead, false);
            Add(RequestTypeEnum.InvitationList, "GET", "/v3.0/api/tenants/{id}/invitations", OperationAccessEnum.Tenant, Permissions.InvitationsManage, false);
            Add(RequestTypeEnum.InvitationCreate, "POST", "/v3.0/api/tenants/{id}/invitations", OperationAccessEnum.Tenant, Permissions.InvitationsManage, false);
            Add(RequestTypeEnum.InvitationRevoke, "DELETE", "/v3.0/api/tenants/{id}/invitations/{invitationId}", OperationAccessEnum.Tenant, Permissions.InvitationsManage, false);
            Add(RequestTypeEnum.InboxList, "GET", "/v3.0/api/invitations", OperationAccessEnum.Authenticated, null, false);
            Add(RequestTypeEnum.InboxAccept, "POST", "/v3.0/api/invitations/{id}/accept", OperationAccessEnum.Authenticated, null, true);
            Add(RequestTypeEnum.InboxDecline, "POST", "/v3.0/api/invitations/{id}/decline", OperationAccessEnum.Authenticated, null, true);
            Add(RequestTypeEnum.RoleList, "GET", "/v3.0/api/roles", OperationAccessEnum.Authenticated, null, false);
            Add(RequestTypeEnum.AuditList, "GET", "/v3.0/api/audit", OperationAccessEnum.Tenant, Permissions.AuditRead, false);
            Add(RequestTypeEnum.AuditRead, "GET", "/v3.0/api/audit/{id}", OperationAccessEnum.Tenant, Permissions.AuditRead, false);
            Add(RequestTypeEnum.AuditDelete, "DELETE", "/v3.0/api/audit/{id}", OperationAccessEnum.Tenant, Permissions.AuditDelete, false);
            Add(RequestTypeEnum.AuditDeleteByFilter, "DELETE", "/v3.0/api/audit", OperationAccessEnum.Tenant, Permissions.AuditDelete, false);
            Add(RequestTypeEnum.RequestHistoryList, "GET", "/v3.0/api/request-history", OperationAccessEnum.Tenant, Permissions.RequestsRead, false);
            Add(RequestTypeEnum.RequestHistorySummary, "GET", "/v3.0/api/request-history/summary", OperationAccessEnum.Tenant, Permissions.RequestsRead, false);
            Add(RequestTypeEnum.RequestHistoryRead, "GET", "/v3.0/api/request-history/{id}", OperationAccessEnum.Tenant, Permissions.RequestsRead, false);
            Add(RequestTypeEnum.RequestHistoryDelete, "DELETE", "/v3.0/api/request-history/{id}", OperationAccessEnum.Tenant, Permissions.RequestsDelete, false);
            Add(RequestTypeEnum.RequestHistoryDeleteByFilter, "DELETE", "/v3.0/api/request-history", OperationAccessEnum.Tenant, Permissions.RequestsDelete, false);
            Add(RequestTypeEnum.BillingPlans, "GET", "/v3.0/api/billing/plans", OperationAccessEnum.Anonymous, null, false);
            Add(RequestTypeEnum.BillingSubscription, "GET", "/v3.0/api/billing/subscription", OperationAccessEnum.Tenant, Permissions.BillingRead, false);
            Add(RequestTypeEnum.BillingEntitlements, "GET", "/v3.0/api/billing/entitlements", OperationAccessEnum.Tenant, Permissions.BillingRead, false);
            Add(RequestTypeEnum.BillingCheckout, "POST", "/v3.0/api/billing/checkout", OperationAccessEnum.Tenant, Permissions.BillingManage, true);
            Add(RequestTypeEnum.BillingPortal, "POST", "/v3.0/api/billing/portal", OperationAccessEnum.Tenant, Permissions.BillingManage, true);
            Add(RequestTypeEnum.BillingWebhook, "POST", "/v3.0/api/billing/webhooks/{provider}", OperationAccessEnum.Anonymous, null, false);
            Add(RequestTypeEnum.MachineEnroll, "POST", "/v3.0/api/machines/enroll", OperationAccessEnum.Anonymous, null, false);
            Add(RequestTypeEnum.MachineSignOut, "POST", "/v3.0/api/machines/sign-out", OperationAccessEnum.Anonymous, null, false);
            Add(RequestTypeEnum.MachineList, "GET", "/v3.0/api/machines", OperationAccessEnum.Tenant, Permissions.MachinesRead, false);
            Add(RequestTypeEnum.MachineSummary, "GET", "/v3.0/api/machines/summary", OperationAccessEnum.Tenant, Permissions.MachinesRead, false);
            Add(RequestTypeEnum.MachineRead, "GET", "/v3.0/api/machines/{id}", OperationAccessEnum.Tenant, Permissions.MachinesRead, false);
            Add(RequestTypeEnum.MachineRename, "PUT", "/v3.0/api/machines/{id}", OperationAccessEnum.Tenant, Permissions.MachinesManageOwn, false);
            Add(RequestTypeEnum.MachineDelete, "DELETE", "/v3.0/api/machines/{id}", OperationAccessEnum.Tenant, Permissions.MachinesManageOwn, false);
            Add(RequestTypeEnum.MachineRevoke, "POST", "/v3.0/api/machines/{id}/revoke", OperationAccessEnum.Tenant, Permissions.MachinesManageOwn, false);
            Add(RequestTypeEnum.MachineConnections, "GET", "/v3.0/api/machines/{id}/connections", OperationAccessEnum.Tenant, Permissions.MachinesRead, false);
            Add(RequestTypeEnum.DeviceRegister, "POST", "/v3.0/api/devices", OperationAccessEnum.Tenant, Permissions.DevicesOwn, false);
            Add(RequestTypeEnum.DeviceList, "GET", "/v3.0/api/devices", OperationAccessEnum.Tenant, Permissions.DevicesOwn, false);
            Add(RequestTypeEnum.DeviceDelete, "DELETE", "/v3.0/api/devices/{id}", OperationAccessEnum.Tenant, Permissions.DevicesOwn, false);
            Add(RequestTypeEnum.TicketCreate, "POST", "/v3.0/api/ws-tickets", OperationAccessEnum.Tenant, Permissions.TenantRead, false);
            Add(RequestTypeEnum.AdminStats, "GET", "/v3.0/api/admin/stats", OperationAccessEnum.System, Permissions.SystemAdmin, false);
            Add(RequestTypeEnum.AdminUserList, "GET", "/v3.0/api/admin/users", OperationAccessEnum.System, Permissions.SystemAdmin, false);
            Add(RequestTypeEnum.AdminUserRead, "GET", "/v3.0/api/admin/users/{id}", OperationAccessEnum.System, Permissions.SystemAdmin, false);
            Add(RequestTypeEnum.AdminUserUpdate, "PUT", "/v3.0/api/admin/users/{id}", OperationAccessEnum.System, Permissions.SystemAdmin, false);
            Add(RequestTypeEnum.AdminUserDelete, "DELETE", "/v3.0/api/admin/users/{id}", OperationAccessEnum.System, Permissions.SystemAdmin, false);
            Add(RequestTypeEnum.AdminUserPasswordSet, "PUT", "/v3.0/api/admin/users/{id}/password", OperationAccessEnum.System, Permissions.SystemAdmin, false);
            Add(RequestTypeEnum.AdminUserPasswordReset, "POST", "/v3.0/api/admin/users/{id}/password-reset", OperationAccessEnum.System, Permissions.SystemAdmin, false);
            Add(RequestTypeEnum.AdminUserMfaReset, "DELETE", "/v3.0/api/admin/users/{id}/mfa", OperationAccessEnum.System, Permissions.SystemAdmin, false);
            Add(RequestTypeEnum.AdminMachineList, "GET", "/v3.0/api/admin/machines", OperationAccessEnum.System, Permissions.SystemAdmin, false);
            Add(RequestTypeEnum.AdminPlanList, "GET", "/v3.0/api/admin/plans", OperationAccessEnum.System, Permissions.SystemAdmin, false);
            Add(RequestTypeEnum.AdminPlanCreate, "POST", "/v3.0/api/admin/plans", OperationAccessEnum.System, Permissions.SystemAdmin, false);
            Add(RequestTypeEnum.AdminPlanUpdate, "PUT", "/v3.0/api/admin/plans/{id}", OperationAccessEnum.System, Permissions.SystemAdmin, false);
            Add(RequestTypeEnum.AdminOverrideList, "GET", "/v3.0/api/admin/accounts/{accountId}/overrides", OperationAccessEnum.System, Permissions.SystemAdmin, false);
            Add(RequestTypeEnum.AdminOverrideCreate, "POST", "/v3.0/api/admin/accounts/{accountId}/overrides", OperationAccessEnum.System, Permissions.SystemAdmin, false);
            Add(RequestTypeEnum.AdminOverrideDelete, "DELETE", "/v3.0/api/admin/accounts/{accountId}/overrides/{id}", OperationAccessEnum.System, Permissions.SystemAdmin, false);
            Add(RequestTypeEnum.AdminEmailTest, "POST", "/v3.0/api/admin/email/test", OperationAccessEnum.System, Permissions.SystemAdmin, false);
            Add(RequestTypeEnum.AdminCredentialList, "GET", "/v3.0/api/admin/credentials", OperationAccessEnum.System, Permissions.SystemAdmin, false);
            Add(RequestTypeEnum.AdminCredentialRevoke, "DELETE", "/v3.0/api/admin/credentials/{id}", OperationAccessEnum.System, Permissions.SystemAdmin, false);
            Add(RequestTypeEnum.AdminSettingsRead, "GET", "/v3.0/api/admin/settings", OperationAccessEnum.System, Permissions.SystemAdmin, false);
            Add(RequestTypeEnum.AdminSettingsFields, "GET", "/v3.0/api/admin/settings/fields", OperationAccessEnum.System, Permissions.SystemAdmin, false);
            Add(RequestTypeEnum.AdminSettingsUpdate, "PUT", "/v3.0/api/admin/settings", OperationAccessEnum.System, Permissions.SystemAdmin, false);
            Add(RequestTypeEnum.AdminRestart, "POST", "/v3.0/api/admin/restart", OperationAccessEnum.System, Permissions.SystemAdmin, false);
            Add(RequestTypeEnum.RelayHttp, "ANY", "/m/{machineId}/*", OperationAccessEnum.Tenant, Permissions.MachinesRelayOwn, false);
            Add(RequestTypeEnum.RelayWebSocket, "WS", "/m/{machineId}/v3.0/ws", OperationAccessEnum.Tenant, Permissions.MachinesRelayOwn, false);
            Add(RequestTypeEnum.EventsConnect, "WS", "/v3.0/events", OperationAccessEnum.Tenant, Permissions.MachinesRead, false);
            Add(RequestTypeEnum.EventMachineOnline, "EVENT", "machine.online", OperationAccessEnum.Tenant, Permissions.MachinesRead, false);
            Add(RequestTypeEnum.EventMachineOffline, "EVENT", "machine.offline", OperationAccessEnum.Tenant, Permissions.MachinesRead, false);
            Add(RequestTypeEnum.EventMachineUpdated, "EVENT", "machine.updated", OperationAccessEnum.Tenant, Permissions.MachinesRead, false);
            Add(RequestTypeEnum.EventMachineRemoved, "EVENT", "machine.removed", OperationAccessEnum.Tenant, Permissions.MachinesRead, false);
            Add(RequestTypeEnum.EventMachineStatus, "EVENT", "machine.status", OperationAccessEnum.Tenant, Permissions.MachinesRead, false);
            Add(RequestTypeEnum.EventSubscriptionUpdated, "EVENT", "subscription.updated", OperationAccessEnum.Tenant, Permissions.BillingRead, false);
            Add(RequestTypeEnum.TunnelConnect, "WS", "/v3.0/tunnel", OperationAccessEnum.Machine, null, false);
            Add(RequestTypeEnum.TunnelTunnelHello, "TUNNEL", "tunnel.hello", OperationAccessEnum.Machine, null, false);
            Add(RequestTypeEnum.TunnelTunnelWelcome, "TUNNEL", "tunnel.welcome", OperationAccessEnum.Machine, null, false);
            Add(RequestTypeEnum.TunnelTunnelPing, "TUNNEL", "tunnel.ping", OperationAccessEnum.Machine, null, false);
            Add(RequestTypeEnum.TunnelTunnelPong, "TUNNEL", "tunnel.pong", OperationAccessEnum.Machine, null, false);
            Add(RequestTypeEnum.TunnelTunnelGoaway, "TUNNEL", "tunnel.goaway", OperationAccessEnum.Machine, null, false);
            Add(RequestTypeEnum.TunnelHttpRequest, "TUNNEL", "http.request", OperationAccessEnum.Machine, null, false);
            Add(RequestTypeEnum.TunnelHttpResponseStart, "TUNNEL", "http.response.start", OperationAccessEnum.Machine, null, false);
            Add(RequestTypeEnum.TunnelHttpResponseChunk, "TUNNEL", "http.response.chunk", OperationAccessEnum.Machine, null, false);
            Add(RequestTypeEnum.TunnelHttpResponseEnd, "TUNNEL", "http.response.end", OperationAccessEnum.Machine, null, false);
            Add(RequestTypeEnum.TunnelHttpCancel, "TUNNEL", "http.cancel", OperationAccessEnum.Machine, null, false);
            Add(RequestTypeEnum.TunnelWsOpen, "TUNNEL", "ws.open", OperationAccessEnum.Machine, null, false);
            Add(RequestTypeEnum.TunnelWsOpened, "TUNNEL", "ws.opened", OperationAccessEnum.Machine, null, false);
            Add(RequestTypeEnum.TunnelWsFrame, "TUNNEL", "ws.frame", OperationAccessEnum.Machine, null, false);
            Add(RequestTypeEnum.TunnelWsClose, "TUNNEL", "ws.close", OperationAccessEnum.Machine, null, false);
            Add(RequestTypeEnum.TunnelStreamError, "TUNNEL", "stream.error", OperationAccessEnum.Machine, null, false);
            Add(RequestTypeEnum.TunnelMachineStatus, "TUNNEL", "machine.status", OperationAccessEnum.Machine, null, false);
        }

        #endregion

        #region Public-Methods

        /// <summary>
        /// The scope of an operation.
        /// </summary>
        /// <param name="requestType">Operation.</param>
        /// <returns>Scope.</returns>
        /// <exception cref="KeyNotFoundException">The operation has no scope (a programming error caught by the tests).</exception>
        public static OperationScope Get(RequestTypeEnum requestType)
        {
            if (_ByType.TryGetValue(requestType, out OperationScope? scope)) return scope;
            throw new KeyNotFoundException("No operation scope for " + requestType + ".");
        }

        #endregion

        #region Private-Methods

        private static void Add(RequestTypeEnum requestType, string method, string path, OperationAccessEnum access, string? permission, bool sessionOnly)
        {
            OperationScope scope = new OperationScope(requestType, method, path, access, permission, sessionOnly);
            _All.Add(scope);
            _ByType.Add(requestType, scope);
        }

        #endregion
    }
}
