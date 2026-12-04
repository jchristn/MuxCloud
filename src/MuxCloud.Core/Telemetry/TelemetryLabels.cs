namespace MuxCloud.Core.Telemetry
{
    using System;
    using System.Text.RegularExpressions;

    /// <summary>
    /// Keeps metric label values and span tag values low cardinality: anything that does not look like a short
    /// vocabulary word becomes "other". Identifiers, names, URLs, email addresses, and free text never pass.
    /// Thread safety: stateless; safe to call concurrently.
    /// </summary>
    public static class TelemetryLabels
    {
        #region Public-Members

        /// <summary>
        /// The value used for anything outside the vocabulary.
        /// </summary>
        public const string Other = "other";

        #endregion

        #region Private-Members

        private static readonly Regex _Token = new Regex("^[a-z][a-z0-9_.]{0,47}$", RegexOptions.CultureInvariant);
        private static readonly string[] _IdPrefixes = new string[]
        {
            Constants.AccountPrefix,
            Constants.TenantPrefix,
            Constants.UserPrefix,
            Constants.DevicePrefix,
            Constants.SessionPrefix,
            Constants.OneTimeTokenPrefix,
            Constants.EmailVerificationTokenPrefix,
            Constants.PasswordResetTokenPrefix,
            Constants.MembershipPrefix,
            Constants.RolePrefix,
            Constants.PermissionPrefix,
            Constants.RolePermissionPrefix,
            Constants.InvitationPrefix,
            Constants.CredentialPrefix,
            Constants.AccessKeyPrefix,
            Constants.SecretKeyPrefix,
            Constants.MfaFactorPrefix,
            Constants.RecoveryCodePrefix,
            Constants.TenantSelectionTokenPrefix,
            Constants.MfaChallengeTokenPrefix,
            Constants.MachinePrefix,
            Constants.ConnectionPrefix,
            Constants.PlanPrefix,
            Constants.PlanFeaturePrefix,
            Constants.SubscriptionPrefix,
            Constants.EntitlementOverridePrefix,
            Constants.AuditPrefix,
            Constants.RequestPrefix,
            Constants.StreamPrefix,
            Constants.ChannelPrefix,
            Constants.WsTicketPrefix,
            Constants.AccessTokenPrefix,
            Constants.RefreshTokenPrefix
        };

        private static readonly Regex _Name = new Regex("^[A-Za-z][A-Za-z0-9_.]{0,79}$", RegexOptions.CultureInvariant);

        #endregion

        #region Public-Methods

        /// <summary>
        /// A lower-case vocabulary word (letters, digits, underscore, and dot, starting with a letter, at most 48
        /// characters), or <see cref="Other"/>. Values containing an identifier prefix such as usr_ are rejected.
        /// </summary>
        /// <param name="value">Value.</param>
        /// <returns>Label value.</returns>
        public static string Token(string? value)
        {
            if (String.IsNullOrEmpty(value)) return Other;
            string lower = value.Trim().ToLowerInvariant();
            if (!_Token.IsMatch(lower) || LooksLikeId(lower)) return Other;
            return lower;
        }

        /// <summary>
        /// A code-derived name such as a type or method name (letters, digits, underscore, and dot, at most 80
        /// characters), or <see cref="Other"/>.
        /// </summary>
        /// <param name="value">Value.</param>
        /// <returns>Label value.</returns>
        public static string Name(string? value)
        {
            if (String.IsNullOrEmpty(value)) return Other;
            string trimmed = value.Trim();
            return _Name.IsMatch(trimmed) && !LooksLikeId(trimmed.ToLowerInvariant()) ? trimmed : Other;
        }

        /// <summary>
        /// HTTP status class, for example 2xx; 0 and out-of-range codes are "none".
        /// </summary>
        /// <param name="status">Status code.</param>
        /// <returns>Label value.</returns>
        public static string StatusClass(int status)
        {
            if (status < 100 || status > 599) return "none";
            return (status / 100).ToString(System.Globalization.CultureInfo.InvariantCulture) + "xx";
        }

        /// <summary>
        /// Whether a value carries an identifier or token: a known prefix (usr_, mch_, ten_, mca_, and the rest) followed by
        /// at least 12 more characters.
        /// </summary>
        /// <param name="value">Lower-case value.</param>
        /// <returns>True when it looks like an identifier.</returns>
        public static bool LooksLikeId(string? value)
        {
            if (String.IsNullOrEmpty(value)) return false;
            foreach (string known in _IdPrefixes)
            {
                if (value.Length >= known.Length + 12 && value.StartsWith(known, StringComparison.OrdinalIgnoreCase)) return true;
            }

            return false;
        }

        #endregion
    }
}
