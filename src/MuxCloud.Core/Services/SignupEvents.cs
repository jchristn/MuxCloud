namespace MuxCloud.Core.Services
{
    using System.Collections.Generic;

    /// <summary>
    /// Audit event types behind the administrators' digest. They belong to no tenant, carry the email address in the message,
    /// outlive the account, and are kept for <see cref="RetentionDays"/> days.
    /// </summary>
    public static class SignupEvents
    {
        #region Public-Members

        /// <summary>
        /// An account was created.
        /// </summary>
        public const string Registered = "signup.registered";

        /// <summary>
        /// An account's email address was verified.
        /// </summary>
        public const string Verified = "signup.verified";

        /// <summary>
        /// An account was deleted because it was not verified in time.
        /// </summary>
        public const string Expired = "signup.expired";

        /// <summary>
        /// A signup was refused because of its email domain.
        /// </summary>
        public const string Refused = "signup.refused";

        /// <summary>
        /// An email was handed to the provider, or failed. The resource is the template.
        /// </summary>
        public const string EmailSent = "email.send";

        /// <summary>
        /// A daily digest was sent.
        /// </summary>
        public const string DigestSent = "digest.send";

        /// <summary>
        /// Days the events are kept.
        /// </summary>
        public const int RetentionDays = 30;

        /// <summary>
        /// Every event type, for pruning.
        /// </summary>
        public static IReadOnlyList<string> All { get; } = new List<string> { Registered, Verified, Expired, Refused, EmailSent, DigestSent };

        #endregion
    }
}
