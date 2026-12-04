namespace MuxCloud.Core.Settings
{
    using System;

    /// <summary>
    /// One validated change in a settings update.
    /// </summary>
    public class SettingsChange
    {
        #region Public-Members

        /// <summary>
        /// Field being changed.
        /// </summary>
        public SettingsField Field { get; }

        /// <summary>
        /// New normalized value (see <see cref="SettingsField"/>).
        /// </summary>
        public object? Value { get; }

        #endregion

        #region Constructors-and-Factories

        /// <summary>
        /// Instantiate.
        /// </summary>
        /// <param name="field">Field.</param>
        /// <param name="value">Normalized value.</param>
        /// <exception cref="ArgumentNullException">field is null.</exception>
        public SettingsChange(SettingsField field, object? value)
        {
            Field = field ?? throw new ArgumentNullException(nameof(field));
            Value = value;
        }

        #endregion
    }
}
