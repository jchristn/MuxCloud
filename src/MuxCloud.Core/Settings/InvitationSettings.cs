namespace MuxCloud.Core.Settings
{
    using System;

    /// <summary>
    /// Limits on the tenant invitations users send.
    /// </summary>
    public class InvitationSettings
    {
        #region Public-Members

        /// <summary>
        /// Invitations one user may send in any 7 days, across every tenant, whatever became of them. Default 10, minimum 0
        /// (nobody can invite), maximum 100000.
        /// </summary>
        public int MaxPerUserPerWeek
        {
            get { return _MaxPerUserPerWeek; }
            set { _MaxPerUserPerWeek = Math.Clamp(value, 0, 100000); }
        }

        #endregion

        #region Private-Members

        private int _MaxPerUserPerWeek = 10;

        #endregion
    }
}
