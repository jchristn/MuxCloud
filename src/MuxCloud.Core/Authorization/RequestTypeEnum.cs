namespace MuxCloud.Core.Authorization
{
    /// <summary>
    /// Every operation a caller can perform: each REST route, the relay, the events socket and its events, and each tunnel
    /// message. <see cref="OperationScopeMap"/> gives each its method, path, access, and permission.
    /// </summary>
    public enum RequestTypeEnum
    {
        /// <summary>
        /// GET /v3.0/api/health: Health check.
        /// </summary>
        HealthRead = 0,

        /// <summary>
        /// POST /v3.0/api/auth/signup: Sign up.
        /// </summary>
        AuthSignup = 1,

        /// <summary>
        /// POST /v3.0/api/auth/verify: Verify an email address.
        /// </summary>
        AuthVerify = 2,

        /// <summary>
        /// POST /v3.0/api/auth/verify/resend: Resend the verification email.
        /// </summary>
        AuthVerifyResend = 3,

        /// <summary>
        /// POST /v3.0/api/auth/login: Sign in.
        /// </summary>
        AuthLogin = 4,

        /// <summary>
        /// POST /v3.0/api/auth/login/mfa: Finish an MFA sign-in.
        /// </summary>
        AuthLoginMfa = 5,

        /// <summary>
        /// POST /v3.0/api/auth/tenant: Select a tenant after sign-in, or switch tenant when signed in.
        /// </summary>
        AuthTenant = 6,

        /// <summary>
        /// POST /v3.0/api/auth/refresh: Rotate the refresh token.
        /// </summary>
        AuthRefresh = 7,

        /// <summary>
        /// POST /v3.0/api/auth/logout: Sign out.
        /// </summary>
        AuthLogout = 8,

        /// <summary>
        /// POST /v3.0/api/auth/password/forgot: Email a password reset link.
        /// </summary>
        AuthPasswordForgot = 9,

        /// <summary>
        /// POST /v3.0/api/auth/password/reset: Reset a password.
        /// </summary>
        AuthPasswordReset = 10,

        /// <summary>
        /// GET /v3.0/api/auth/me: Current user, tenant, role, and entitlements.
        /// </summary>
        AuthMe = 11,

        /// <summary>
        /// GET /v3.0/api/auth/permissions: The caller's role and effective permissions in the session's tenant.
        /// </summary>
        AuthPermissions = 12,

        /// <summary>
        /// GET /v3.0/api/account: Read the profile.
        /// </summary>
        AccountRead = 13,

        /// <summary>
        /// PUT /v3.0/api/account: Update the profile.
        /// </summary>
        AccountUpdate = 14,

        /// <summary>
        /// DELETE /v3.0/api/account: Delete the account.
        /// </summary>
        AccountDelete = 15,

        /// <summary>
        /// POST /v3.0/api/account/password: Change the password.
        /// </summary>
        AccountPassword = 16,

        /// <summary>
        /// GET /v3.0/api/account/sessions: List sessions.
        /// </summary>
        AccountSessionList = 17,

        /// <summary>
        /// DELETE /v3.0/api/account/sessions/{id}: Revoke a session.
        /// </summary>
        AccountSessionRevoke = 18,

        /// <summary>
        /// GET /v3.0/api/account/mfa: MFA state.
        /// </summary>
        MfaStatus = 19,

        /// <summary>
        /// POST /v3.0/api/account/mfa/enroll: Start MFA enrollment (password step-up).
        /// </summary>
        MfaEnroll = 20,

        /// <summary>
        /// POST /v3.0/api/account/mfa/confirm: Confirm MFA enrollment with a code.
        /// </summary>
        MfaConfirm = 21,

        /// <summary>
        /// POST /v3.0/api/account/mfa/recovery-codes: Replace the MFA recovery codes.
        /// </summary>
        MfaRecoveryCodes = 22,

        /// <summary>
        /// POST /v3.0/api/account/mfa/disable: Turn MFA off.
        /// </summary>
        MfaDisable = 23,

        /// <summary>
        /// POST /v3.0/api/account/credentials: Create an API key credential.
        /// </summary>
        CredentialCreate = 24,

        /// <summary>
        /// GET /v3.0/api/account/credentials: List your API key credentials in the tenant.
        /// </summary>
        CredentialList = 25,

        /// <summary>
        /// GET /v3.0/api/account/credentials/{id}: Read an API key credential.
        /// </summary>
        CredentialRead = 26,

        /// <summary>
        /// DELETE /v3.0/api/account/credentials/{id}: Revoke an API key credential.
        /// </summary>
        CredentialRevoke = 27,

        /// <summary>
        /// GET /v3.0/api/tenants: List your tenants.
        /// </summary>
        TenantList = 28,

        /// <summary>
        /// POST /v3.0/api/tenants: Create a team tenant.
        /// </summary>
        TenantCreate = 29,

        /// <summary>
        /// GET /v3.0/api/tenants/{id}: Read the tenant.
        /// </summary>
        TenantRead = 30,

        /// <summary>
        /// PUT /v3.0/api/tenants/{id}: Rename the tenant.
        /// </summary>
        TenantUpdate = 31,

        /// <summary>
        /// DELETE /v3.0/api/tenants/{id}: Delete the tenant (password confirmed).
        /// </summary>
        TenantDelete = 32,

        /// <summary>
        /// POST /v3.0/api/tenants/{id}/transfer: Transfer ownership.
        /// </summary>
        TenantTransfer = 33,

        /// <summary>
        /// POST /v3.0/api/tenants/{id}/leave: Leave the tenant.
        /// </summary>
        TenantLeave = 34,

        /// <summary>
        /// GET /v3.0/api/tenants/{id}/members: List members.
        /// </summary>
        MemberList = 35,

        /// <summary>
        /// PUT /v3.0/api/tenants/{id}/members/{userId}: Change a member's role.
        /// </summary>
        MemberUpdate = 36,

        /// <summary>
        /// DELETE /v3.0/api/tenants/{id}/members/{userId}: Remove a member.
        /// </summary>
        MemberRemove = 37,

        /// <summary>
        /// GET /v3.0/api/tenants/{id}/members/{userId}/permissions: A member's role and effective permissions.
        /// </summary>
        MemberPermissions = 38,

        /// <summary>
        /// GET /v3.0/api/tenants/{id}/invitations: List the tenant's invitations.
        /// </summary>
        InvitationList = 39,

        /// <summary>
        /// POST /v3.0/api/tenants/{id}/invitations: Invite someone by email.
        /// </summary>
        InvitationCreate = 40,

        /// <summary>
        /// DELETE /v3.0/api/tenants/{id}/invitations/{invitationId}: Revoke a pending invitation.
        /// </summary>
        InvitationRevoke = 41,

        /// <summary>
        /// GET /v3.0/api/invitations: Pending invitations addressed to you.
        /// </summary>
        InboxList = 42,

        /// <summary>
        /// POST /v3.0/api/invitations/{id}/accept: Accept an invitation.
        /// </summary>
        InboxAccept = 43,

        /// <summary>
        /// POST /v3.0/api/invitations/{id}/decline: Decline an invitation.
        /// </summary>
        InboxDecline = 44,

        /// <summary>
        /// GET /v3.0/api/roles: Built-in roles and their permissions.
        /// </summary>
        RoleList = 45,

        /// <summary>
        /// GET /v3.0/api/audit: Audit records of the tenant.
        /// </summary>
        AuditList = 46,

        /// <summary>
        /// GET /v3.0/api/audit/{id}: Read an audit record.
        /// </summary>
        AuditRead = 47,

        /// <summary>
        /// DELETE /v3.0/api/audit/{id}: Delete an audit record.
        /// </summary>
        AuditDelete = 48,

        /// <summary>
        /// DELETE /v3.0/api/audit: Delete audit records by filter.
        /// </summary>
        AuditDeleteByFilter = 49,

        /// <summary>
        /// GET /v3.0/api/request-history: List requests.
        /// </summary>
        RequestHistoryList = 50,

        /// <summary>
        /// GET /v3.0/api/request-history/summary: Summarize requests.
        /// </summary>
        RequestHistorySummary = 51,

        /// <summary>
        /// GET /v3.0/api/request-history/{id}: Read a request.
        /// </summary>
        RequestHistoryRead = 52,

        /// <summary>
        /// DELETE /v3.0/api/request-history/{id}: Delete a request.
        /// </summary>
        RequestHistoryDelete = 53,

        /// <summary>
        /// DELETE /v3.0/api/request-history: Delete requests by filter.
        /// </summary>
        RequestHistoryDeleteByFilter = 54,

        /// <summary>
        /// GET /v3.0/api/billing/plans: List public plans.
        /// </summary>
        BillingPlans = 55,

        /// <summary>
        /// GET /v3.0/api/billing/subscription: The tenant's subscription.
        /// </summary>
        BillingSubscription = 56,

        /// <summary>
        /// GET /v3.0/api/billing/entitlements: The tenant's effective entitlements.
        /// </summary>
        BillingEntitlements = 57,

        /// <summary>
        /// POST /v3.0/api/billing/checkout: Start checkout.
        /// </summary>
        BillingCheckout = 58,

        /// <summary>
        /// POST /v3.0/api/billing/portal: Open the billing portal.
        /// </summary>
        BillingPortal = 59,

        /// <summary>
        /// POST /v3.0/api/billing/webhooks/{provider}: Billing provider webhook.
        /// </summary>
        BillingWebhook = 60,

        /// <summary>
        /// POST /v3.0/api/machines/enroll: Enroll a machine (email, password, and MFA code).
        /// </summary>
        MachineEnroll = 61,

        /// <summary>
        /// POST /v3.0/api/machines/sign-out: A machine signs itself out with a proof.
        /// </summary>
        MachineSignOut = 62,

        /// <summary>
        /// GET /v3.0/api/machines: List the tenant's machines.
        /// </summary>
        MachineList = 63,

        /// <summary>
        /// GET /v3.0/api/machines/summary: Machine counts.
        /// </summary>
        MachineSummary = 64,

        /// <summary>
        /// GET /v3.0/api/machines/{id}: Read a machine.
        /// </summary>
        MachineRead = 65,

        /// <summary>
        /// PUT /v3.0/api/machines/{id}: Rename a machine (machines.manage for any machine).
        /// </summary>
        MachineRename = 66,

        /// <summary>
        /// DELETE /v3.0/api/machines/{id}: Delete a machine (machines.manage for any machine).
        /// </summary>
        MachineDelete = 67,

        /// <summary>
        /// POST /v3.0/api/machines/{id}/revoke: Revoke a machine (machines.manage for any machine).
        /// </summary>
        MachineRevoke = 68,

        /// <summary>
        /// GET /v3.0/api/machines/{id}/connections: Connection history.
        /// </summary>
        MachineConnections = 69,

        /// <summary>
        /// POST /v3.0/api/devices: Register a push device.
        /// </summary>
        DeviceRegister = 70,

        /// <summary>
        /// GET /v3.0/api/devices: List your push devices.
        /// </summary>
        DeviceList = 71,

        /// <summary>
        /// DELETE /v3.0/api/devices/{id}: Remove a push device.
        /// </summary>
        DeviceDelete = 72,

        /// <summary>
        /// POST /v3.0/api/ws-tickets: Issue a WebSocket ticket for the session's tenant.
        /// </summary>
        TicketCreate = 73,

        /// <summary>
        /// GET /v3.0/api/admin/stats: Service statistics.
        /// </summary>
        AdminStats = 74,

        /// <summary>
        /// GET /v3.0/api/admin/users: List users.
        /// </summary>
        AdminUserList = 75,

        /// <summary>
        /// GET /v3.0/api/admin/users/{id}: Read a user.
        /// </summary>
        AdminUserRead = 76,

        /// <summary>
        /// PUT /v3.0/api/admin/users/{id}: Update a user.
        /// </summary>
        AdminUserUpdate = 77,

        /// <summary>
        /// DELETE /v3.0/api/admin/users/{id}: Delete a user.
        /// </summary>
        AdminUserDelete = 78,

        /// <summary>
        /// PUT /v3.0/api/admin/users/{id}/password: Set a user's password.
        /// </summary>
        AdminUserPasswordSet = 79,

        /// <summary>
        /// POST /v3.0/api/admin/users/{id}/password-reset: Email a user a reset link.
        /// </summary>
        AdminUserPasswordReset = 80,

        /// <summary>
        /// DELETE /v3.0/api/admin/users/{id}/mfa: Turn a user's MFA off.
        /// </summary>
        AdminUserMfaReset = 81,

        /// <summary>
        /// GET /v3.0/api/admin/machines: List all machines.
        /// </summary>
        AdminMachineList = 82,

        /// <summary>
        /// GET /v3.0/api/admin/plans: List all plans.
        /// </summary>
        AdminPlanList = 83,

        /// <summary>
        /// POST /v3.0/api/admin/plans: Create a plan.
        /// </summary>
        AdminPlanCreate = 84,

        /// <summary>
        /// PUT /v3.0/api/admin/plans/{id}: Update a plan.
        /// </summary>
        AdminPlanUpdate = 85,

        /// <summary>
        /// GET /v3.0/api/admin/accounts/{accountId}/overrides: List entitlement overrides.
        /// </summary>
        AdminOverrideList = 86,

        /// <summary>
        /// POST /v3.0/api/admin/accounts/{accountId}/overrides: Create an entitlement override.
        /// </summary>
        AdminOverrideCreate = 87,

        /// <summary>
        /// DELETE /v3.0/api/admin/accounts/{accountId}/overrides/{id}: Delete an entitlement override.
        /// </summary>
        AdminOverrideDelete = 88,

        /// <summary>
        /// POST /v3.0/api/admin/email/test: Send a test email.
        /// </summary>
        AdminEmailTest = 89,

        /// <summary>
        /// GET /v3.0/api/admin/credentials: List API key credentials of every tenant.
        /// </summary>
        AdminCredentialList = 90,

        /// <summary>
        /// DELETE /v3.0/api/admin/credentials/{id}: Revoke any API key credential.
        /// </summary>
        AdminCredentialRevoke = 91,

        /// <summary>
        /// GET /v3.0/api/admin/settings: Effective settings.
        /// </summary>
        AdminSettingsRead = 92,

        /// <summary>
        /// GET /v3.0/api/admin/settings/fields: Settings field metadata.
        /// </summary>
        AdminSettingsFields = 93,

        /// <summary>
        /// PUT /v3.0/api/admin/settings: Update settings.
        /// </summary>
        AdminSettingsUpdate = 94,

        /// <summary>
        /// POST /v3.0/api/admin/restart: Restart the server.
        /// </summary>
        AdminRestart = 95,

        /// <summary>
        /// ANY /m/{machineId}/*: Relayed REST and server-sent events to a machine (machines.relay.any for machines others enrolled).
        /// </summary>
        RelayHttp = 96,

        /// <summary>
        /// WS /m/{machineId}/v3.0/ws: Relayed WebSocket to a machine (machines.relay.any for machines others enrolled).
        /// </summary>
        RelayWebSocket = 97,

        /// <summary>
        /// WS /v3.0/events: The events socket of the ticket's tenant.
        /// </summary>
        EventsConnect = 98,

        /// <summary>
        /// machine.online: Event: a machine of the tenant connected.
        /// </summary>
        EventMachineOnline = 99,

        /// <summary>
        /// machine.offline: Event: a machine of the tenant disconnected.
        /// </summary>
        EventMachineOffline = 100,

        /// <summary>
        /// machine.updated: Event: a machine of the tenant changed.
        /// </summary>
        EventMachineUpdated = 101,

        /// <summary>
        /// machine.removed: Event: a machine of the tenant was deleted.
        /// </summary>
        EventMachineRemoved = 102,

        /// <summary>
        /// machine.status: Event: run and approval status of a machine of the tenant.
        /// </summary>
        EventMachineStatus = 103,

        /// <summary>
        /// subscription.updated: Event: the tenant's entitlements changed.
        /// </summary>
        EventSubscriptionUpdated = 104,

        /// <summary>
        /// WS /v3.0/tunnel: A machine's tunnel, authenticated by its proof.
        /// </summary>
        TunnelConnect = 105,

        /// <summary>
        /// tunnel.hello: Tunnel message tunnel.hello.
        /// </summary>
        TunnelTunnelHello = 106,

        /// <summary>
        /// tunnel.welcome: Tunnel message tunnel.welcome.
        /// </summary>
        TunnelTunnelWelcome = 107,

        /// <summary>
        /// tunnel.ping: Tunnel message tunnel.ping.
        /// </summary>
        TunnelTunnelPing = 108,

        /// <summary>
        /// tunnel.pong: Tunnel message tunnel.pong.
        /// </summary>
        TunnelTunnelPong = 109,

        /// <summary>
        /// tunnel.goaway: Tunnel message tunnel.goaway.
        /// </summary>
        TunnelTunnelGoaway = 110,

        /// <summary>
        /// http.request: Tunnel message http.request.
        /// </summary>
        TunnelHttpRequest = 111,

        /// <summary>
        /// http.response.start: Tunnel message http.response.start.
        /// </summary>
        TunnelHttpResponseStart = 112,

        /// <summary>
        /// http.response.chunk: Tunnel message http.response.chunk.
        /// </summary>
        TunnelHttpResponseChunk = 113,

        /// <summary>
        /// http.response.end: Tunnel message http.response.end.
        /// </summary>
        TunnelHttpResponseEnd = 114,

        /// <summary>
        /// http.cancel: Tunnel message http.cancel.
        /// </summary>
        TunnelHttpCancel = 115,

        /// <summary>
        /// ws.open: Tunnel message ws.open.
        /// </summary>
        TunnelWsOpen = 116,

        /// <summary>
        /// ws.opened: Tunnel message ws.opened.
        /// </summary>
        TunnelWsOpened = 117,

        /// <summary>
        /// ws.frame: Tunnel message ws.frame.
        /// </summary>
        TunnelWsFrame = 118,

        /// <summary>
        /// ws.close: Tunnel message ws.close.
        /// </summary>
        TunnelWsClose = 119,

        /// <summary>
        /// stream.error: Tunnel message stream.error.
        /// </summary>
        TunnelStreamError = 120,

        /// <summary>
        /// machine.status: Tunnel message machine.status.
        /// </summary>
        TunnelMachineStatus = 121,

        /// <summary>
        /// GET /v3.0/api/auth/signup: What the signup form needs, such as the CAPTCHA site key.
        /// </summary>
        AuthSignupOptions = 122
    }
}
