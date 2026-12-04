namespace MuxCloud.Protocol
{
    using System;
    using System.Collections.Generic;

    /// <summary>
    /// Capability names exchanged in the handshake. A side only uses a feature both sides advertise, so the welcome's
    /// capabilities are the negotiated set. Within protocol 3 a capability describes what a side implements
    /// (<see cref="Base"/>) or an opt-in the user turned on (<see cref="OptIn"/>), never a version difference.
    /// Each side builds its advertised list explicitly from what it implements and has enabled; neither side advertises
    /// <see cref="All"/>, which grows as newer packages define more names.
    /// Thread safety: immutable; safe to share.
    /// </summary>
    public static class TunnelCapabilities
    {
        #region Public-Members

        /// <summary>
        /// Relayed HTTP requests and responses.
        /// </summary>
        public const string HttpRelay = "http.relay";

        /// <summary>
        /// Streamed HTTP response bodies (server-sent events pass through as chunks).
        /// </summary>
        public const string HttpStreaming = "http.streaming";

        /// <summary>
        /// Cancellation of in-flight relayed requests.
        /// </summary>
        public const string HttpCancel = "http.cancel";

        /// <summary>
        /// Relayed WebSocket channels.
        /// </summary>
        public const string WsRelay = "ws.relay";

        /// <summary>
        /// Machine status pushes.
        /// </summary>
        public const string MachineStatus = "machine.status";

        /// <summary>
        /// Encrypted endpoint sync (opt-in). A machine advertises it only while the user has endpoint sync turned on, and
        /// the cloud only while sync is enabled on the server.
        /// </summary>
        public const string EndpointSync = "endpoints.sync";

        /// <summary>
        /// The relay capabilities, in canonical order: what Mux Cloud's relay implements and advertises. A machine
        /// advertises only the ones it implements, from its own explicit list.
        /// </summary>
        public static readonly IReadOnlyList<string> Base = new List<string> { HttpRelay, HttpStreaming, HttpCancel, WsRelay, MachineStatus };

        /// <summary>
        /// Capabilities that carry opt-in state: advertised only while the feature is turned on.
        /// </summary>
        public static readonly IReadOnlyList<string> OptIn = new List<string> { EndpointSync };

        /// <summary>
        /// Every capability name this package defines (<see cref="Base"/> then <see cref="OptIn"/>), in canonical order.
        /// This list grows with newer packages: build an advertised list explicitly instead of sending it.
        /// </summary>
        public static readonly IReadOnlyList<string> All = new List<string> { HttpRelay, HttpStreaming, HttpCancel, WsRelay, MachineStatus, EndpointSync };

        #endregion

        #region Public-Methods

        /// <summary>
        /// Whether a capability name is defined by this package.
        /// </summary>
        /// <param name="capability">Capability name; null returns false.</param>
        /// <returns>True when the name is in <see cref="All"/> (ordinal comparison).</returns>
        public static bool IsKnown(string? capability)
        {
            if (String.IsNullOrEmpty(capability)) return false;
            foreach (string name in All)
            {
                if (String.Equals(name, capability, StringComparison.Ordinal)) return true;
            }

            return false;
        }

        #endregion
    }
}
