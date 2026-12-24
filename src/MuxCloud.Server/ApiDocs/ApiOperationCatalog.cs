namespace MuxCloud.Server.ApiDocs
{
    using System;
    using System.Collections.Generic;
    using MuxCloud.Core.Authorization;
    using MuxCloud.Core.Database;
    using MuxCloud.Core.Models;
    using MuxCloud.Core.Requests;
    using MuxCloud.Core.Responses;
    using MuxCloud.Protocol;
    using MuxCloud.Server.Handlers;

    /// <summary>
    /// The request and response shape of every REST operation (REST_API.md), so the OpenAPI document declares
    /// parameters, bodies, and response schemas that the API Explorer and generated clients can build from.
    /// Thread safety: the catalog is built once and read only.
    /// </summary>
    public static class ApiOperationCatalog
    {
        #region Private-Members

        private static readonly List<ApiFilter> _MachineFilters = new List<ApiFilter>
        {
            ApiFilter.Flag("online", "true for machines connected now, false for the others."),
            ApiFilter.Text("name", "Name contains (case-insensitive)."),
            ApiFilter.Flag("includeRevoked", "Include revoked machines. Default false.")
        };

        private static readonly List<ApiFilter> _AuditFilters = new List<ApiFilter>
        {
            ApiFilter.Text("tenantId", "Tenant (system administrators only; others see their session's tenant)."),
            ApiFilter.Text("eventType", "Event type, for example auth.login or authorization.denied."),
            ApiFilter.Text("result", "success, failure, or denied."),
            ApiFilter.Text("userId", "Acting user id."),
            ApiFilter.Text("sourceIp", "Source IP address.")
        };

        private static readonly List<ApiFilter> _RequestFilters = new List<ApiFilter>
        {
            ApiFilter.Text("tenantId", "Tenant (system administrators only; others see their session's tenant)."),
            ApiFilter.Text("method", "HTTP method, for example GET."),
            ApiFilter.Integer("statusCode", "Exact status code."),
            ApiFilter.Integer("statusMin", "Lowest status code, inclusive."),
            ApiFilter.Integer("statusMax", "Highest status code, inclusive."),
            ApiFilter.Flag("failed", "true for status 400 and above, false for below."),
            ApiFilter.Number("minDurationMs", "Shortest duration in milliseconds, inclusive."),
            ApiFilter.Number("maxDurationMs", "Longest duration in milliseconds, inclusive."),
            ApiFilter.Text("requestId", "The X-Request-Id the request was answered with."),
            ApiFilter.Text("pathContains", "Path contains."),
            ApiFilter.Text("userId", "Calling user id.")
        };

        private static readonly Dictionary<RequestTypeEnum, ApiOperation> _Operations = Build();

        #endregion

        #region Public-Methods

        /// <summary>
        /// The shape of an operation, or null when the catalog does not describe it (WebSocket, event, and tunnel
        /// operations, which are not REST routes).
        /// </summary>
        /// <param name="requestType">Operation.</param>
        /// <returns>Shape, or null.</returns>
        public static ApiOperation? Get(RequestTypeEnum requestType)
        {
            return _Operations.TryGetValue(requestType, out ApiOperation? operation) ? operation : null;
        }

        /// <summary>
        /// Every described operation.
        /// </summary>
        /// <returns>Operations by request type. Never null.</returns>
        public static IReadOnlyDictionary<RequestTypeEnum, ApiOperation> All()
        {
            return _Operations;
        }

        #endregion

        #region Private-Methods

        private static ApiOperation Op(Type? body, int status, Type? response)
        {
            return new ApiOperation { Body = body, Status = status, Response = response };
        }

        private static ApiOperation List(Type item, ListSort sort, List<ApiFilter>? filters = null)
        {
            return new ApiOperation { Response = item, Page = true, Sort = sort, Filters = filters ?? new List<ApiFilter>() };
        }

        private static Dictionary<RequestTypeEnum, ApiOperation> Build()
        {
            List<ApiFilter> adminMachineFilters = new List<ApiFilter>(_MachineFilters) { ApiFilter.Text("userId", "Enrolling user id.") };
            List<ApiFilter> summaryFilters = new List<ApiFilter>(_RequestFilters) { new ApiFilter("bucketMinutes", "integer", "Bucket width in minutes, 1 or more.", "int32", true) };
            List<ApiFilter> credentialFilters = new List<ApiFilter>
            {
                ApiFilter.Text("tenantId", "Tenant id."),
                ApiFilter.Text("userId", "Owning user id."),
                ApiFilter.Flag("includeRevoked", "Include revoked credentials. Default false.")
            };

            Dictionary<RequestTypeEnum, ApiOperation> ops = new Dictionary<RequestTypeEnum, ApiOperation>
            {
                { RequestTypeEnum.HealthRead, Op(null, 200, typeof(HealthResponse)) },
                { RequestTypeEnum.AuthSignupOptions, Op(null, 200, typeof(SignupOptionsResponse)) },
                { RequestTypeEnum.AuthSignup, Op(typeof(SignupRequest), 201, typeof(SignupResponse)) },
                { RequestTypeEnum.AuthVerify, Op(typeof(TokenRequest), 200, typeof(VerifiedResponse)) },
                { RequestTypeEnum.AuthVerifyResend, Op(typeof(EmailRequest), 202, typeof(AcceptedResponse)) },
                { RequestTypeEnum.AuthLogin, new ApiOperation { Body = typeof(LoginRequest), Response = typeof(LoginResponse), AlternateStatus = 202, AlternateResponse = typeof(MfaRequiredResponse) } },
                { RequestTypeEnum.AuthLoginMfa, Op(typeof(LoginMfaRequest), 200, typeof(LoginResponse)) },
                { RequestTypeEnum.AuthTenant, Op(typeof(TenantSelectRequest), 200, typeof(LoginResponse)) },
                { RequestTypeEnum.AuthRefresh, Op(typeof(RefreshRequest), 200, typeof(LoginResponse)) },
                { RequestTypeEnum.AuthLogout, Op(null, 204, null) },
                { RequestTypeEnum.AuthPasswordForgot, Op(typeof(EmailRequest), 202, typeof(AcceptedResponse)) },
                { RequestTypeEnum.AuthPasswordReset, Op(typeof(ResetPasswordRequest), 200, typeof(ResetResponse)) },
                { RequestTypeEnum.AuthMe, Op(null, 200, typeof(MeResponse)) },
                { RequestTypeEnum.AuthPermissions, Op(null, 200, typeof(PermissionsResponse)) },
                { RequestTypeEnum.AccountRead, Op(null, 200, typeof(UserDto)) },
                { RequestTypeEnum.AccountUpdate, Op(typeof(UpdateProfileRequest), 200, typeof(UserDto)) },
                { RequestTypeEnum.AccountDelete, Op(typeof(PasswordConfirmRequest), 204, null) },
                { RequestTypeEnum.AccountPassword, Op(typeof(ChangePasswordRequest), 204, null) },
                { RequestTypeEnum.AccountSessionList, List(typeof(SessionDto), ListSorts.Sessions) },
                { RequestTypeEnum.AccountSessionRevoke, Op(null, 204, null) },
                { RequestTypeEnum.MfaStatus, Op(null, 200, typeof(MfaStatus)) },
                { RequestTypeEnum.MfaEnroll, Op(typeof(PasswordConfirmRequest), 200, typeof(MfaEnrollment)) },
                { RequestTypeEnum.MfaConfirm, Op(typeof(MfaCodeRequest), 200, typeof(RecoveryCodesResult)) },
                { RequestTypeEnum.MfaRecoveryCodes, Op(typeof(MfaCodeRequest), 200, typeof(RecoveryCodesResult)) },
                { RequestTypeEnum.MfaDisable, Op(typeof(MfaDisableRequest), 204, null) },
                { RequestTypeEnum.CredentialCreate, Op(typeof(CredentialCreateRequest), 201, typeof(CredentialCreatedResponse)) },
                { RequestTypeEnum.CredentialList, List(typeof(CredentialDto), ListSorts.Credentials) },
                { RequestTypeEnum.CredentialRead, Op(null, 200, typeof(CredentialDto)) },
                { RequestTypeEnum.CredentialRevoke, Op(null, 204, null) },
                { RequestTypeEnum.TenantList, List(typeof(TenantDto), ListSorts.Tenants) },
                { RequestTypeEnum.TenantCreate, Op(typeof(RenameRequest), 201, typeof(TenantDto)) },
                { RequestTypeEnum.TenantRead, Op(null, 200, typeof(TenantDto)) },
                { RequestTypeEnum.TenantUpdate, Op(typeof(RenameRequest), 200, typeof(TenantDto)) },
                { RequestTypeEnum.TenantDelete, Op(typeof(PasswordConfirmRequest), 204, null) },
                { RequestTypeEnum.TenantTransfer, Op(typeof(TenantTransferRequest), 204, null) },
                { RequestTypeEnum.TenantLeave, Op(null, 204, null) },
                { RequestTypeEnum.MemberList, List(typeof(MemberDto), ListSorts.Members) },
                { RequestTypeEnum.MemberUpdate, Op(typeof(MemberRoleRequest), 200, typeof(MemberDto)) },
                { RequestTypeEnum.MemberRemove, Op(null, 204, null) },
                { RequestTypeEnum.MemberPermissions, Op(null, 200, typeof(PermissionsResponse)) },
                { RequestTypeEnum.InvitationList, List(typeof(InvitationDto), ListSorts.Invitations) },
                { RequestTypeEnum.InvitationCreate, Op(typeof(InvitationCreateRequest), 201, typeof(InvitationDto)) },
                { RequestTypeEnum.InvitationRevoke, Op(null, 204, null) },
                { RequestTypeEnum.InboxList, List(typeof(InvitationDto), ListSorts.Invitations) },
                { RequestTypeEnum.InboxAccept, Op(null, 200, typeof(TenantDto)) },
                { RequestTypeEnum.InboxDecline, Op(null, 204, null) },
                { RequestTypeEnum.RoleList, List(typeof(RoleDto), ListSorts.Roles) },
                { RequestTypeEnum.AuditList, List(typeof(AuditRecordDto), ListSorts.Audit, _AuditFilters) },
                { RequestTypeEnum.AuditRead, Op(null, 200, typeof(AuditRecordDto)) },
                { RequestTypeEnum.AuditDelete, Op(null, 204, null) },
                { RequestTypeEnum.AuditDeleteByFilter, new ApiOperation { Response = typeof(DeletedCountResponse), TimeRange = true, Filters = _AuditFilters } },
                { RequestTypeEnum.RequestHistoryList, List(typeof(RequestHistoryEntry), ListSorts.RequestHistory, _RequestFilters) },
                { RequestTypeEnum.RequestHistorySummary, new ApiOperation { Response = typeof(RequestHistorySummary), TimeRange = true, Filters = summaryFilters } },
                { RequestTypeEnum.RequestHistoryRead, Op(null, 200, typeof(RequestHistoryEntry)) },
                { RequestTypeEnum.RequestHistoryDelete, Op(null, 204, null) },
                { RequestTypeEnum.RequestHistoryDeleteByFilter, new ApiOperation { Response = typeof(DeletedCountResponse), TimeRange = true, Filters = _RequestFilters } },
                { RequestTypeEnum.BillingPlans, List(typeof(PlanDto), ListSorts.Plans) },
                { RequestTypeEnum.BillingSubscription, Op(null, 200, typeof(SubscriptionDto)) },
                { RequestTypeEnum.BillingEntitlements, Op(null, 200, typeof(EffectiveEntitlements)) },
                { RequestTypeEnum.BillingCheckout, Op(typeof(CheckoutRequest), 200, typeof(UrlResponse)) },
                { RequestTypeEnum.BillingPortal, Op(null, 200, typeof(UrlResponse)) },
                { RequestTypeEnum.BillingWebhook, new ApiOperation { FreeFormBody = true, Response = typeof(AcceptedResponse) } },
                { RequestTypeEnum.MachineEnroll, Op(typeof(EnrollRequest), 201, typeof(EnrollResponse)) },
                { RequestTypeEnum.MachineSignOut, Op(typeof(MachineSignOutRequest), 204, null) },
                { RequestTypeEnum.MachineList, List(typeof(MachineDto), ListSorts.Machines, _MachineFilters) },
                { RequestTypeEnum.MachineSummary, Op(null, 200, typeof(MachineSummary)) },
                { RequestTypeEnum.MachineRead, Op(null, 200, typeof(MachineDto)) },
                { RequestTypeEnum.MachineRename, Op(typeof(RenameRequest), 200, typeof(MachineDto)) },
                { RequestTypeEnum.MachineDelete, Op(null, 204, null) },
                { RequestTypeEnum.MachineRevoke, Op(null, 200, typeof(MachineDto)) },
                { RequestTypeEnum.MachineConnections, List(typeof(MachineConnectionDto), ListSorts.Connections) },
                { RequestTypeEnum.DeviceRegister, Op(typeof(DeviceRegisterRequest), 201, typeof(DeviceDto)) },
                { RequestTypeEnum.DeviceList, List(typeof(DeviceDto), ListSorts.Devices) },
                { RequestTypeEnum.DeviceDelete, Op(null, 204, null) },
                { RequestTypeEnum.TicketCreate, Op(null, 201, typeof(WsTicketResponse)) },
                { RequestTypeEnum.AdminStats, Op(null, 200, typeof(AdminStatsResponse)) },
                { RequestTypeEnum.AdminUserList, List(typeof(UserDto), ListSorts.Users, new List<ApiFilter> { ApiFilter.Text("email", "Email contains.") }) },
                { RequestTypeEnum.AdminUserRead, Op(null, 200, typeof(UserDto)) },
                { RequestTypeEnum.AdminUserUpdate, Op(typeof(AdminUserUpdateRequest), 200, typeof(UserDto)) },
                { RequestTypeEnum.AdminUserDelete, Op(null, 204, null) },
                { RequestTypeEnum.AdminUserPasswordSet, Op(typeof(AdminSetPasswordRequest), 204, null) },
                { RequestTypeEnum.AdminUserPasswordReset, Op(null, 202, typeof(AcceptedResponse)) },
                { RequestTypeEnum.AdminUserMfaReset, Op(null, 204, null) },
                { RequestTypeEnum.AdminMachineList, List(typeof(MachineDto), ListSorts.Machines, adminMachineFilters) },
                { RequestTypeEnum.AdminPlanList, List(typeof(PlanDto), ListSorts.Plans) },
                { RequestTypeEnum.AdminPlanCreate, Op(typeof(PlanSaveRequest), 201, typeof(PlanDto)) },
                { RequestTypeEnum.AdminPlanUpdate, Op(typeof(PlanSaveRequest), 200, typeof(PlanDto)) },
                { RequestTypeEnum.AdminOverrideList, List(typeof(EntitlementOverrideDto), ListSorts.Overrides) },
                { RequestTypeEnum.AdminOverrideCreate, Op(typeof(OverrideCreateRequest), 201, typeof(EntitlementOverrideDto)) },
                { RequestTypeEnum.AdminOverrideDelete, Op(null, 204, null) },
                { RequestTypeEnum.AdminEmailTest, Op(typeof(EmailTestRequest), 202, typeof(AcceptedResponse)) },
                { RequestTypeEnum.AdminCredentialList, List(typeof(CredentialDto), ListSorts.Credentials, credentialFilters) },
                { RequestTypeEnum.AdminCredentialRevoke, Op(null, 204, null) },
                { RequestTypeEnum.AdminSettingsRead, Op(null, 200, typeof(AdminSettingsResponse)) },
                { RequestTypeEnum.AdminSettingsFields, new ApiOperation { Response = typeof(SettingsFieldInfo), Array = true } },
                { RequestTypeEnum.AdminSettingsUpdate, new ApiOperation { FreeFormBody = true, Response = typeof(AdminSettingsResponse) } },
                { RequestTypeEnum.AdminRestart, Op(null, 202, typeof(AcceptedResponse)) }
            };
            return ops;
        }

        #endregion
    }
}
