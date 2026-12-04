namespace MuxCloud.Core.Telemetry
{
    using System;
    using System.Collections.Generic;
    using System.Diagnostics.Metrics;

    /// <summary>
    /// Machine tunnel lifecycle instruments: handshakes, disconnects by close reason, heartbeat evictions, frames and
    /// bytes, and the live tunnel gauge.
    /// Thread safety: safe to call concurrently; every method is best effort and never throws.
    /// </summary>
    public static class TunnelMetrics
    {
        #region Public-Members

        /// <summary>
        /// Sources of the live tunnel gauge (muxcloud_tunnels_online).
        /// </summary>
        public static readonly TelemetryGauge Online = TelemetryCatalog.Gauge("muxcloud_tunnels_online", "Machines with a live tunnel.");

        #endregion

        #region Private-Members

        private static readonly Counter<long> _Handshakes = TelemetryCatalog.Counter("muxcloud_tunnel_handshakes_total", "Tunnel handshakes by result.", "result");
        private static readonly Histogram<double> _HandshakeDuration = TelemetryCatalog.Seconds("muxcloud_tunnel_handshake_duration_seconds", "Time from upgrade to welcome or refusal.", "result");
        private static readonly Counter<long> _Disconnects = TelemetryCatalog.Counter("muxcloud_tunnel_disconnects_total", "Tunnel disconnects by close reason.", "reason");
        private static readonly Histogram<double> _ConnectionDuration = TelemetryCatalog.Seconds("muxcloud_tunnel_connection_duration_seconds", "How long tunnels stayed up, by close reason.", "reason");
        private static readonly Counter<long> _Evictions = TelemetryCatalog.Counter("muxcloud_tunnel_heartbeat_evictions_total", "Tunnels closed for missed heartbeats.");
        private static readonly Counter<long> _Frames = TelemetryCatalog.Counter("muxcloud_tunnel_frames_total", "Tunnel frames by direction.", "direction");
        private static readonly Counter<long> _Bytes = TelemetryCatalog.Counter("muxcloud_tunnel_bytes_total", "Tunnel frame bytes by direction.", "direction");

        #endregion

        #region Public-Methods

        /// <summary>
        /// Record a handshake.
        /// </summary>
        /// <param name="result">success, bad_handshake, unauthorized, revoked, unsupported_version, clock_skew, rate_limited, or failed.</param>
        /// <param name="seconds">Duration in seconds.</param>
        public static void Handshake(string result, double seconds)
        {
            try
            {
                KeyValuePair<string, object?> tag = new KeyValuePair<string, object?>("result", TelemetryLabels.Token(result));
                _Handshakes.Add(1, tag);
                _HandshakeDuration.Record(Math.Max(0, seconds), tag);
            }
            catch (Exception)
            {
            }
        }

        /// <summary>
        /// Record a tunnel that closed after a successful handshake.
        /// </summary>
        /// <param name="closeCode">WebSocket close code.</param>
        /// <param name="seconds">How long the tunnel was up.</param>
        public static void Disconnect(int closeCode, double seconds)
        {
            try
            {
                KeyValuePair<string, object?> tag = new KeyValuePair<string, object?>("reason", CloseReason(closeCode));
                _Disconnects.Add(1, tag);
                _ConnectionDuration.Record(Math.Max(0, seconds), tag);
            }
            catch (Exception)
            {
            }
        }

        /// <summary>
        /// Count a tunnel closed for missed heartbeats.
        /// </summary>
        public static void HeartbeatEviction()
        {
            try
            {
                _Evictions.Add(1);
            }
            catch (Exception)
            {
            }
        }

        /// <summary>
        /// Count one frame.
        /// </summary>
        /// <param name="inbound">True for machine to cloud, false for cloud to machine.</param>
        /// <param name="bytes">Frame size.</param>
        public static void Frame(bool inbound, long bytes)
        {
            try
            {
                KeyValuePair<string, object?> tag = new KeyValuePair<string, object?>("direction", inbound ? "inbound" : "outbound");
                _Frames.Add(1, tag);
                _Bytes.Add(Math.Max(0, bytes), tag);
            }
            catch (Exception)
            {
            }
        }

        /// <summary>
        /// Low-cardinality name of a close code.
        /// </summary>
        /// <param name="closeCode">Close code.</param>
        /// <returns>Reason label.</returns>
        public static string CloseReason(int closeCode)
        {
            return closeCode switch
            {
                1000 => "normal",
                1001 => "going_away",
                1006 => "abnormal",
                1011 => "server_error",
                4400 => "bad_handshake",
                4401 => "unauthorized",
                4403 => "revoked",
                4408 => "heartbeat_timeout",
                4409 => "replaced",
                4426 => "unsupported_version",
                4429 => "rate_limited",
                4503 => "draining",
                _ => TelemetryLabels.Other
            };
        }

        #endregion

        #region Internal-Methods

        #endregion
    }
}
