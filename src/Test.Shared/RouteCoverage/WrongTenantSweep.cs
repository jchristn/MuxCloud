namespace Test.Shared.RouteCoverage
{
    using System;
    using System.Collections.Generic;
    using System.Linq;
    using System.Net;
    using System.Net.Http;
    using System.Threading;
    using System.Threading.Tasks;
    using MuxCloud.Core.Authorization;
    using MuxCloud.Core.Models;

    /// <summary>
    /// The wrong-tenant half of the route coverage gate: every list a caller reads leaves out the other tenant, every
    /// probe in <see cref="RouteCoverageMatrix"/> is refused, and afterwards every record of the other tenant is intact.
    /// Thread safety: stateless.
    /// </summary>
    public static class WrongTenantSweep
    {
        #region Public-Methods

        /// <summary>
        /// Run the list checks: the caller's GET responses mention nothing of the other tenant, and where the entry says
        /// so, the other owner's response on the same route does.
        /// </summary>
        /// <param name="f">Server.</param>
        /// <param name="w">World.</param>
        /// <param name="operations">Operations to check, from the OpenAPI document.</param>
        /// <param name="token">Cancellation token.</param>
        /// <returns>Number of routes checked.</returns>
        /// <exception cref="TestAssertionException">A list mentions the other tenant, or a control does not.</exception>
        public static async Task<int> ListsAsync(ServerFixture f, RouteCoverageWorld w, IReadOnlyList<OpenApiOperation> operations, CancellationToken token)
        {
            int checkedRoutes = 0;
            using (HttpClient caller = f.BearerClient(w.CallerToken))
            using (HttpClient other = f.BearerClient(w.OtherToken))
            {
                foreach (OpenApiOperation op in operations)
                {
                    RouteCoverageEntry entry = RouteCoverageMatrix.All[RequestTypeOf(f, op)];
                    if (!entry.ListExcludesOtherTenant) continue;
                    HttpResponseMessage response = await caller.SendAsync(RouteRequests.Create(op.Method, RouteRequests.Concrete(op.Path, w.TenantId), w.Password), token).ConfigureAwait(false);
                    string body = await response.Content.ReadAsStringAsync(token).ConfigureAwait(false);
                    TestAssert.Equal(HttpStatusCode.OK, response.StatusCode, op + " for the caller: " + body);
                    string? leaked = w.MentionsOther(body);
                    TestAssert.True(leaked == null, op + " leaks the other tenant's " + leaked + ": " + body);
                    if (entry.ListControl)
                    {
                        HttpResponseMessage control = await other.SendAsync(RouteRequests.Create(op.Method, RouteRequests.Concrete(op.Path, w.OtherTenantId), w.Password), token).ConfigureAwait(false);
                        string controlBody = await control.Content.ReadAsStringAsync(token).ConfigureAwait(false);
                        TestAssert.True(w.MentionsOther(controlBody) != null, op + " control: the other owner sees their own records: " + controlBody);
                    }

                    checkedRoutes++;
                }
            }

            return checkedRoutes;
        }

        /// <summary>
        /// Send every probe of the operations' entries.
        /// </summary>
        /// <param name="f">Server.</param>
        /// <param name="w">World.</param>
        /// <param name="operations">Operations, from the OpenAPI document.</param>
        /// <param name="token">Cancellation token.</param>
        /// <returns>Number of probes sent.</returns>
        /// <exception cref="TestAssertionException">A probe got another status or body.</exception>
        public static async Task<int> ProbesAsync(ServerFixture f, RouteCoverageWorld w, IReadOnlyList<OpenApiOperation> operations, CancellationToken token)
        {
            int sent = 0;
            using (HttpClient caller = f.BearerClient(w.CallerToken))
            using (HttpClient anonymous = f.BearerClient(null))
            {
                foreach (OpenApiOperation op in operations)
                {
                    foreach (WrongTenantProbe probe in RouteCoverageMatrix.All[RequestTypeOf(f, op)].Probes)
                    {
                        Dictionary<string, string> path = probe.PathParameters.ToDictionary(p => p.Key, p => w.Resolve(p.Value), StringComparer.Ordinal);
                        Dictionary<string, string> query = probe.QueryParameters.ToDictionary(p => p.Key, p => w.Resolve(p.Value), StringComparer.Ordinal);
                        string target = RouteRequests.Concrete(op.Path, w.TenantId, path) + RouteRequests.Query(query, probe.ExtraQuery);
                        HttpRequestMessage request = RouteRequests.Create(op.Method, target, w.Password, probe.Body?.Invoke(w));
                        HttpResponseMessage response = await (probe.Anonymous ? anonymous : caller).SendAsync(request, token).ConfigureAwait(false);
                        string body = await response.Content.ReadAsStringAsync(token).ConfigureAwait(false);
                        string what = op + " (" + probe.Description + ", " + op.Method + " " + target + ")";
                        TestAssert.Equal(probe.Expected, response.StatusCode, what + ": " + body);
                        if (probe.BodyContains != null) TestAssert.True(body.Contains(probe.BodyContains, StringComparison.Ordinal), what + " body has " + probe.BodyContains + ": " + body);
                        if ((int)response.StatusCode < 300) TestAssert.True(w.MentionsOther(body) == null, what + " leaks the other tenant: " + body);
                        sent++;
                    }
                }
            }

            return sent;
        }

        /// <summary>
        /// Check that every record of the other tenant is as the world left it.
        /// </summary>
        /// <param name="f">Server.</param>
        /// <param name="w">World.</param>
        /// <param name="token">Cancellation token.</param>
        /// <returns>Task.</returns>
        /// <exception cref="TestAssertionException">A record changed or is gone.</exception>
        public static async Task IntactAsync(ServerFixture f, RouteCoverageWorld w, CancellationToken token)
        {
            Tenant? tenant = await f.Server.Database.Tenants.ReadAsync(w.OtherTenantId, token).ConfigureAwait(false);
            TestAssert.True(tenant != null && tenant.Name == "Alpha" && tenant.Active, "the other tenant is intact");
            TenantMembership? owner = await f.Server.Database.Memberships.ReadAsync(w.OtherTenantId, w.OtherUserId, token).ConfigureAwait(false);
            TestAssert.True(owner != null && owner.Role == RoleNames.Owner, "the other owner still owns the other tenant");
            Machine? machine = await f.Server.Database.Machines.ReadAsync(w.OtherTenantId, w.Resolve(WorldResourceEnum.OtherMachine), token).ConfigureAwait(false);
            TestAssert.True(machine != null && machine.Name == "alpha-box" && machine.RevokedUtc == null, "the other tenant's machine is intact");
            Credential? credential = await f.Server.Database.Credentials.ReadAsync(w.Resolve(WorldResourceEnum.OtherCredential), token).ConfigureAwait(false);
            TestAssert.True(credential != null && credential.RevokedUtc == null, "the other tenant's credential is intact");
            TestAssert.True(await f.Server.Database.Devices.ReadAsync(w.OtherTenantId, w.Resolve(WorldResourceEnum.OtherDevice), token).ConfigureAwait(false) != null, "the other tenant's device is intact");
            Invitation? invitation = await f.Server.Database.Invitations.ReadAsync(w.OtherTenantId, w.Resolve(WorldResourceEnum.OtherInvitation), token).ConfigureAwait(false);
            TestAssert.True(invitation != null && invitation.Status == "pending", "the other tenant's invitation is still pending");
            TestAssert.True(await f.Server.Database.Audit.ReadAsync(w.OtherTenantId, w.Resolve(WorldResourceEnum.OtherAuditRecord), token).ConfigureAwait(false) != null, "the other tenant's audit record is intact");
            TestAssert.True(await f.Server.Database.RequestHistory.ReadAsync(w.OtherTenantId, w.Resolve(WorldResourceEnum.OtherRequest), token).ConfigureAwait(false) != null, "the other tenant's request is intact");
            AuthSession? session = await f.Server.Database.Sessions.ReadAsync(w.Resolve(WorldResourceEnum.OtherSession), token).ConfigureAwait(false);
            TestAssert.True(session != null && session.RevokedUtc == null, "the other owner's session is intact");
            using (HttpClient other = f.BearerClient(w.OtherToken))
            {
                TestAssert.Equal(HttpStatusCode.OK, (await other.GetAsync("/v3.0/api/machines/" + w.Resolve(WorldResourceEnum.OtherMachine), token).ConfigureAwait(false)).StatusCode, "the other owner still reads their machine");
            }
        }

        /// <summary>
        /// The operation an OpenAPI operation belongs to, through the server's route table.
        /// </summary>
        /// <param name="f">Server.</param>
        /// <param name="op">Operation.</param>
        /// <returns>Request type.</returns>
        /// <exception cref="TestAssertionException">No route matches.</exception>
        public static RequestTypeEnum RequestTypeOf(ServerFixture f, OpenApiOperation op)
        {
            ArgumentNullException.ThrowIfNull(f);
            ArgumentNullException.ThrowIfNull(op);
            foreach (MuxCloud.Server.Routes.RouteEntry route in f.Server.Routes.All)
            {
                if (String.Equals(route.Method.ToString(), op.Method, StringComparison.OrdinalIgnoreCase) && route.Path == op.Path) return route.RequestType;
            }

            throw new TestAssertionException(op + " is in the OpenAPI document but not in the route table.");
        }

        #endregion
    }
}
