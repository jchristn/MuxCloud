namespace MuxCloud.Core.Enums
{
    /// <summary>
    /// What the CAPTCHA provider said about a token.
    /// </summary>
    public enum CaptchaStatusEnum
    {
        /// <summary>
        /// The provider did not give a usable answer, so nothing is known.
        /// </summary>
        Unavailable = 0,

        /// <summary>
        /// The token is valid.
        /// </summary>
        Accepted = 1,

        /// <summary>
        /// The token is invalid, expired, already used, or was issued for another site or form.
        /// </summary>
        Rejected = 2,

        /// <summary>
        /// The provider does not accept the server's own secret key.
        /// </summary>
        InvalidSecret = 3
    }
}
