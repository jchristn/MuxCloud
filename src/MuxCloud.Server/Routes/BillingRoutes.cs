namespace MuxCloud.Server.Routes
{
    using MuxCloud.Core.Authorization;
    using MuxCloud.Server.Handlers;
    using WatsonWebserver;
    using WatsonWebserver.Core;

    /// <summary>
    /// Plans, subscription, entitlements, checkout, portal, and provider webhooks.
    /// </summary>
    public class BillingRoutes : RouteRegistrar
    {
        #region Constructors-and-Factories

        /// <summary>
        /// Instantiate.
        /// </summary>
        /// <param name="server">Server.</param>
        public BillingRoutes(MuxCloudServer server) : base(server)
        {
        }

        #endregion

        #region Public-Methods

        /// <inheritdoc />
        public override void Register(Webserver app)
        {
            BillingHandler h = new BillingHandler(Server);
            Add(app, RequestTypeEnum.BillingPlans, "Billing", "List public plans", h.PlansAsync);
            Add(app, RequestTypeEnum.BillingSubscription, "Billing", "Current subscription", h.SubscriptionAsync);
            Add(app, RequestTypeEnum.BillingEntitlements, "Billing", "Effective entitlements", h.EntitlementsAsync);
            Add(app, RequestTypeEnum.BillingCheckout, "Billing", "Start checkout", h.CheckoutAsync);
            Add(app, RequestTypeEnum.BillingPortal, "Billing", "Open the billing portal", h.PortalAsync);
            Add(app, RequestTypeEnum.BillingWebhook, "Billing", "Billing provider webhook", h.WebhookAsync, true);
        }

        #endregion
    }
}
