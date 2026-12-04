namespace MuxCloud.Core.Settings
{
    using System.Collections.Generic;

    /// <summary>
    /// The outcome of validating a settings update body: either per-field errors, or the changes to apply.
    /// </summary>
    public class SettingsUpdate
    {
        #region Public-Members

        /// <summary>
        /// Per-field errors. When any exist, nothing is applied. Never null.
        /// </summary>
        public List<SettingsFieldError> Errors { get; } = new List<SettingsFieldError>();

        /// <summary>
        /// Validated changes, excluding unchanged values and secrets sent back as masks. Never null.
        /// </summary>
        public List<SettingsChange> Changes { get; } = new List<SettingsChange>();

        /// <summary>
        /// Whether the update is valid.
        /// </summary>
        public bool IsValid
        {
            get { return Errors.Count == 0; }
        }

        #endregion
    }
}
