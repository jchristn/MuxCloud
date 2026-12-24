namespace MuxCloud.Core.Exceptions
{
    using System;

    /// <summary>
    /// Stable error codes carried in <c>ErrorResponse.code</c>. Clients localize these; the message is English fallback
    /// text. Codes are PascalCase and never change meaning once published.
    /// </summary>
    public static class ErrorCodes
    {
        #region Public-Members

        /// <summary>
        /// The request is malformed or a value is invalid (400).
        /// </summary>
        public const string BadRequest = "BadRequest";

        /// <summary>
        /// The request needs an authenticated caller (401).
        /// </summary>
        public const string Unauthorized = "Unauthorized";

        /// <summary>
        /// The email or password is incorrect (401).
        /// </summary>
        public const string InvalidCredentials = "InvalidCredentials";

        /// <summary>
        /// A token is missing, unknown, used, or expired (400 for one-time tokens, 401 for refresh tokens).
        /// </summary>
        public const string InvalidToken = "InvalidToken";

        /// <summary>
        /// The plan does not include the feature or the limit is reached (402).
        /// </summary>
        public const string EntitlementExceeded = "EntitlementExceeded";

        /// <summary>
        /// The caller may not perform the operation (403).
        /// </summary>
        public const string Forbidden = "Forbidden";

        /// <summary>
        /// The account has not verified its email address (403).
        /// </summary>
        public const string EmailNotVerified = "EmailNotVerified";

        /// <summary>
        /// A cookie-authenticated write came from a foreign origin (403).
        /// </summary>
        public const string OriginNotAllowed = "OriginNotAllowed";

        /// <summary>
        /// The account is disabled (403).
        /// </summary>
        public const string AccountDisabled = "AccountDisabled";

        /// <summary>
        /// The resource does not exist or belongs to someone else (404).
        /// </summary>
        public const string NotFound = "NotFound";

        /// <summary>
        /// The request conflicts with current state (409).
        /// </summary>
        public const string Conflict = "Conflict";

        /// <summary>
        /// 400: several fields of a form are invalid; each is listed in errors.
        /// </summary>
        public const string ValidationFailed = "ValidationFailed";

        /// <summary>
        /// 409: the settings file is missing or read only, so settings cannot be saved.
        /// </summary>
        public const string SettingsNotWritable = "SettingsNotWritable";

        /// <summary>
        /// 409: the host cannot restart the server.
        /// </summary>
        public const string RestartUnavailable = "RestartUnavailable";

        /// <summary>
        /// An account with the email address already exists (409).
        /// </summary>
        public const string EmailInUse = "EmailInUse";

        /// <summary>
        /// The request body is too large (413).
        /// </summary>
        public const string BodyTooLarge = "BodyTooLarge";

        /// <summary>
        /// The client is too old for this server (426).
        /// </summary>
        public const string ClientUpgradeRequired = "ClientUpgradeRequired";

        /// <summary>
        /// Too many attempts; retry after the Retry-After interval (429).
        /// </summary>
        public const string TooManyAttempts = "TooManyAttempts";

        /// <summary>
        /// The user has sent as many invitations as they may in 7 days; retry after the Retry-After interval (429).
        /// </summary>
        public const string InvitationLimitReached = "InvitationLimitReached";

        /// <summary>
        /// An unexpected server error (500).
        /// </summary>
        public const string InternalServerError = "InternalServerError";

        /// <summary>
        /// The feature is not configured on this server (501).
        /// </summary>
        public const string NotImplemented = "NotImplemented";

        /// <summary>
        /// The machine could not be reached through its tunnel (502).
        /// </summary>
        public const string LoopbackFailed = "LoopbackFailed";

        /// <summary>
        /// The machine is offline (503).
        /// </summary>
        public const string MachineOffline = "MachineOffline";

        /// <summary>
        /// The machine is handling its maximum number of concurrent relayed requests (503).
        /// </summary>
        public const string TooManyStreams = "TooManyStreams";

        /// <summary>
        /// The machine did not respond in time (504).
        /// </summary>
        public const string Timeout = "Timeout";

        /// <summary>
        /// The password was right and the account uses MFA: finish with the code (202 at login).
        /// </summary>
        public const string MfaRequired = "MfaRequired";

        /// <summary>
        /// The MFA code or recovery code is wrong, already used, or MFA is not set up (400).
        /// </summary>
        public const string InvalidMfaCode = "InvalidMfaCode";

        /// <summary>
        /// The user belongs to several tenants and the request did not say which (409).
        /// </summary>
        public const string TenantSelectionRequired = "TenantSelectionRequired";

        /// <summary>
        /// The change would leave a tenant without an owner (409).
        /// </summary>
        public const string LastOwner = "LastOwner";

        #endregion
    }
}
