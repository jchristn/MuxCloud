namespace MuxCloud.Core.Telemetry
{
    using System;
    using System.Collections.Generic;
    using System.Diagnostics.Metrics;

    /// <summary>
    /// Account events socket instruments: published events, fan-out deliveries, drops, and the subscriber gauge.
    /// Thread safety: safe to call concurrently; every method is best effort and never throws.
    /// </summary>
    public static class EventMetrics
    {
        #region Public-Members

        /// <summary>
        /// Sources of the subscriber gauge (muxcloud_event_subscribers).
        /// </summary>
        public static readonly TelemetryGauge Subscribers = TelemetryCatalog.Gauge("muxcloud_event_subscribers", "Connected account event sockets.");

        #endregion

        #region Private-Members

        private static readonly Counter<long> _Published = TelemetryCatalog.Counter("muxcloud_events_published_total", "Events published, by type.", "type");
        private static readonly Counter<long> _Delivered = TelemetryCatalog.Counter("muxcloud_events_delivered_total", "Event copies queued to sockets, by type.", "type");
        private static readonly Counter<long> _Dropped = TelemetryCatalog.Counter("muxcloud_events_dropped_total", "Event copies dropped because a socket's queue was full.");

        #endregion

        #region Public-Methods

        /// <summary>
        /// Record a published event.
        /// </summary>
        /// <param name="type">Event type, for example machine.online.</param>
        /// <param name="recipients">Sockets it was queued to.</param>
        public static void Published(string type, int recipients)
        {
            try
            {
                KeyValuePair<string, object?> tag = new KeyValuePair<string, object?>("type", TelemetryLabels.Token(type));
                _Published.Add(1, tag);
                if (recipients > 0) _Delivered.Add(recipients, tag);
            }
            catch (Exception)
            {
            }
        }

        /// <summary>
        /// Count a dropped event copy.
        /// </summary>
        public static void Dropped()
        {
            try
            {
                _Dropped.Add(1);
            }
            catch (Exception)
            {
            }
        }

        #endregion

        #region Internal-Methods

        #endregion
    }
}
