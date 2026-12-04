namespace MuxCloud.Core.Enums
{
    /// <summary>
    /// When a saved setting takes effect.
    /// </summary>
    public enum SettingsApplyModeEnum
    {
        /// <summary>
        /// Immediately, on the running server.
        /// </summary>
        Live = 0,

        /// <summary>
        /// After the server restarts.
        /// </summary>
        Restart = 1
    }
}
