namespace MuxCloud.Server.Routes
{
    using System;
    using MuxCloud.Core.Authorization;
    using WatsonWebserver.Core;

    /// <summary>
    /// One registered REST route.
    /// </summary>
    public class RouteEntry
    {
        #region Public-Members

        /// <summary>
        /// HTTP method.
        /// </summary>
        public HttpMethod Method { get; }

        /// <summary>
        /// Path template; {name} segments are parameters. Never null.
        /// </summary>
        public string Path { get; }

        /// <summary>
        /// Whether the route is in the post-authentication table, so anonymous callers get 401 before the handler runs.
        /// </summary>
        public bool Authenticated { get; }

        /// <summary>
        /// Operation the route performs; <see cref="OperationScopeMap"/> holds its access and permission.
        /// </summary>
        public RequestTypeEnum RequestType { get; }

        #endregion

        #region Constructors-and-Factories

        /// <summary>
        /// Instantiate.
        /// </summary>
        /// <param name="method">HTTP method.</param>
        /// <param name="path">Path template.</param>
        /// <param name="authenticated">Whether the route needs a signed-in caller.</param>
        /// <param name="requestType">Operation the route performs.</param>
        /// <exception cref="ArgumentNullException">path is null.</exception>
        public RouteEntry(HttpMethod method, string path, bool authenticated, RequestTypeEnum requestType)
        {
            ArgumentNullException.ThrowIfNull(path);
            Method = method;
            Path = path;
            Authenticated = authenticated;
            RequestType = requestType;
        }

        #endregion
    }
}
