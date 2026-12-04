namespace MuxCloud.Core.Settings
{
    using System;

    /// <summary>
    /// Minimum versions of the clients that call the REST API and the events socket. Each client sends
    /// <c>X-Mux-Client: web/&lt;version&gt;</c> or <c>mobile/&lt;version&gt;</c>; a request without the header counts as an
    /// unidentified 2.0.0 client. An empty minimum (the default for all three) retires nothing.
    /// </summary>
    public class ClientSettings
    {
        #region Public-Members

        /// <summary>
        /// Lowest accepted web dashboard version, for example 3.0.0, or empty for no minimum. Default empty.
        /// </summary>
        public string MinimumWebVersion
        {
            get { return _MinimumWebVersion; }
            set { _MinimumWebVersion = (value ?? String.Empty).Trim(); }
        }

        /// <summary>
        /// Lowest accepted mobile app version, or empty for no minimum. Default empty.
        /// </summary>
        public string MinimumMobileVersion
        {
            get { return _MinimumMobileVersion; }
            set { _MinimumMobileVersion = (value ?? String.Empty).Trim(); }
        }

        /// <summary>
        /// Lowest accepted version for requests without a recognized X-Mux-Client header (which count as 2.0.0), or empty
        /// for no minimum. Default empty. Machine routes (enroll, sign-out), health, the relay, and the dashboard files are
        /// never checked.
        /// </summary>
        public string MinimumUnidentifiedVersion
        {
            get { return _MinimumUnidentifiedVersion; }
            set { _MinimumUnidentifiedVersion = (value ?? String.Empty).Trim(); }
        }

        #endregion

        #region Private-Members

        private string _MinimumWebVersion = String.Empty;
        private string _MinimumMobileVersion = String.Empty;
        private string _MinimumUnidentifiedVersion = String.Empty;

        #endregion
    }
}
