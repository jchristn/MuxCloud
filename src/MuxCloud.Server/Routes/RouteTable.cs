namespace MuxCloud.Server.Routes
{
    using System;
    using System.Collections.Generic;

    /// <summary>
    /// Every REST route the registrars added, in registration order. Tests walk it to check that each authenticated route
    /// rejects anonymous callers.
    /// Thread safety: safe to read concurrently; routes are added once at startup.
    /// </summary>
    public class RouteTable
    {
        #region Public-Members

        /// <summary>
        /// Routes, in registration order.
        /// </summary>
        public IReadOnlyList<RouteEntry> All
        {
            get
            {
                lock (_Lock)
                {
                    return new List<RouteEntry>(_Routes);
                }
            }
        }

        #endregion

        #region Private-Members

        private readonly object _Lock = new object();
        private readonly List<RouteEntry> _Routes = new List<RouteEntry>();

        #endregion

        #region Public-Methods

        /// <summary>
        /// Record a route.
        /// </summary>
        /// <param name="entry">Route.</param>
        /// <exception cref="ArgumentNullException">entry is null.</exception>
        public void Add(RouteEntry entry)
        {
            ArgumentNullException.ThrowIfNull(entry);
            lock (_Lock)
            {
                _Routes.Add(entry);
            }
        }

        #endregion
    }
}
