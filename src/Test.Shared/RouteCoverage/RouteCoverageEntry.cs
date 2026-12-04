namespace Test.Shared.RouteCoverage
{
    using System;
    using System.Collections.Generic;
    using MuxCloud.Core.Authorization;

    /// <summary>
    /// The route coverage gate's cases for one REST route. The anonymous case of an authenticated route (401) and the
    /// non-admin case (403 for each role the operation scope leaves out) follow from <see cref="OperationScopeMap"/>;
    /// this entry adds what the scope cannot say: the status of an anonymous route called with an empty body, and the
    /// wrong-tenant cases.
    /// Thread safety: immutable after construction.
    /// </summary>
    public sealed class RouteCoverageEntry
    {
        #region Public-Members

        /// <summary>
        /// Operation.
        /// </summary>
        public RequestTypeEnum RequestType { get; }

        /// <summary>
        /// For an anonymous route, the status it answers an anonymous caller who sends an empty JSON object; null for an
        /// authenticated route (always 401).
        /// </summary>
        public int? AnonymousStatus { get; }

        /// <summary>
        /// Requests that name another tenant's records. Never null; may be empty when <see cref="ListExcludesOtherTenant"/>
        /// or <see cref="NotTenantScopedReason"/> covers the route.
        /// </summary>
        public IReadOnlyList<WrongTenantProbe> Probes { get; }

        /// <summary>
        /// For a GET route: the caller's response must not mention any record of the other tenant.
        /// </summary>
        public bool ListExcludesOtherTenant { get; }

        /// <summary>
        /// With <see cref="ListExcludesOtherTenant"/>: the other tenant's own owner gets a response that does mention one
        /// of its records, which shows the exclusion is real rather than an empty route.
        /// </summary>
        public bool ListControl { get; }

        /// <summary>
        /// Why the route has no wrong-tenant request (it names no tenant record), or null when it has one.
        /// </summary>
        public string? NotTenantScopedReason { get; }

        #endregion

        #region Constructors-and-Factories

        /// <summary>
        /// Instantiate.
        /// </summary>
        /// <param name="requestType">Operation.</param>
        /// <param name="anonymousStatus">Anonymous route status, or null.</param>
        /// <param name="probes">Wrong-tenant requests; null means none.</param>
        /// <param name="listExcludesOtherTenant">Whether the GET response must not mention the other tenant.</param>
        /// <param name="listControl">Whether the other tenant's owner sees one of its records on the same route.</param>
        /// <param name="notTenantScopedReason">Why there is no wrong-tenant request, or null.</param>
        public RouteCoverageEntry(RequestTypeEnum requestType, int? anonymousStatus, IReadOnlyList<WrongTenantProbe>? probes, bool listExcludesOtherTenant, bool listControl, string? notTenantScopedReason)
        {
            RequestType = requestType;
            AnonymousStatus = anonymousStatus;
            Probes = probes ?? new List<WrongTenantProbe>();
            ListExcludesOtherTenant = listExcludesOtherTenant;
            ListControl = listControl;
            NotTenantScopedReason = String.IsNullOrWhiteSpace(notTenantScopedReason) ? null : notTenantScopedReason;
        }

        #endregion
    }
}
