namespace MuxCloud.Server.Routes
{
    using MuxCloud.Core.Authorization;
    using MuxCloud.Server.Handlers;
    using WatsonWebserver;
    using WatsonWebserver.Core;

    /// <summary>
    /// Request history (administrators).
    /// </summary>
    public class RequestHistoryRoutes : RouteRegistrar
    {
        #region Constructors-and-Factories

        /// <summary>
        /// Instantiate.
        /// </summary>
        /// <param name="server">Server.</param>
        public RequestHistoryRoutes(MuxCloudServer server) : base(server)
        {
        }

        #endregion

        #region Public-Methods

        /// <inheritdoc />
        public override void Register(Webserver app)
        {
            RequestHistoryHandler h = new RequestHistoryHandler(Server);
            Add(app, RequestTypeEnum.RequestHistoryList, "RequestHistory", "List requests", h.ListAsync);
            Add(app, RequestTypeEnum.RequestHistorySummary, "RequestHistory", "Summarize requests", h.SummaryAsync);
            Add(app, RequestTypeEnum.RequestHistoryRead, "RequestHistory", "Read a request", h.GetAsync);
            Add(app, RequestTypeEnum.RequestHistoryDelete, "RequestHistory", "Delete a request", h.DeleteAsync);
            Add(app, RequestTypeEnum.RequestHistoryDeleteByFilter, "RequestHistory", "Delete requests by filter", h.DeleteByFilterAsync);
        }

        #endregion
    }
}
