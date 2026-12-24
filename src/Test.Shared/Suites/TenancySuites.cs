namespace Test.Shared.Suites
{
    using System;
    using System.Collections.Generic;
    using System.Linq;
    using System.Net;
    using System.Net.Http;
    using System.Threading;
    using System.Threading.Tasks;
    using MuxCloud.Core.Models;
    using MuxCloud.Core.Requests;
    using MuxCloud.Core.Responses;
    using Touchstone.Core;

    /// <summary>
    /// Tenancy (ENDPOINT_SYNC_PLAN.md P3.8): sign-in with one and with several tenants, tenant selection and switching,
    /// tenant-bound tokens, invitations, role changes, member removal, ownership transfer, last-owner protection, and
    /// tenant deletion.
    /// </summary>
    public static class TenancySuites
    {
        #region Private-Members

        private const string _Bob = "bob@example.com";
        private const string _Carol = "carol@example.com";
        private const string _Dave = "dave@example.com";
        private const string _Password = "tenant password 123";

        #endregion

        #region Public-Methods

        /// <summary>
        /// Tenancy suite.
        /// </summary>
        /// <returns>Suite.</returns>
        public static TestSuiteDescriptor Tenancy()
        {
            const string suite = "Tenancy";
            return new TestSuiteDescriptor(suite, "Tenants, membership, and tenant-bound sessions", new List<TestCaseDescriptor>
            {
                Cases.Async(suite, "LoginOneTenant", "A user with one tenant signs straight in to it as owner, and /auth/me reports the tenant and permissions", async (CancellationToken token) =>
                {
                    await using (ServerFixture f = await ServerFixture.StartAsync(token).ConfigureAwait(false))
                    {
                        await f.CreateVerifiedUserAsync(_Bob, _Password, token).ConfigureAwait(false);
                        LoginResponse login = await f.MobileLoginAsync(_Bob, _Password, token).ConfigureAwait(false);
                        TestAssert.True(login.Status == LoginStatus.Authenticated && !String.IsNullOrEmpty(login.AccessToken), "signed in");
                        TestAssert.True(login.Tenant != null && login.Tenant.IsPersonal && login.Tenant.Role == "owner" && login.Tenants.Count == 1, "personal tenant as owner");
                        using (HttpClient b = f.BearerClient(login.AccessToken))
                        {
                            MeResponse me = await ServerFixture.ReadAsync<MeResponse>(await b.GetAsync("/v3.0/api/auth/me", token).ConfigureAwait(false), token).ConfigureAwait(false);
                            TestAssert.True(me.Tenant.TenantId == login.Tenant!.TenantId && me.Permissions.Contains("machines.enroll") && !me.Permissions.Contains("system.admin"), "me tenant and permissions");
                            PermissionsResponse perms = await ServerFixture.ReadAsync<PermissionsResponse>(await b.GetAsync("/v3.0/api/auth/permissions", token).ConfigureAwait(false), token).ConfigureAwait(false);
                            TestAssert.True(perms.Role == "owner" && perms.Permissions.Contains("tenant.delete"), "effective permissions");
                            PagedResult<RoleDto> roles = await ServerFixture.ReadAsync<PagedResult<RoleDto>>(await b.GetAsync("/v3.0/api/roles", token).ConfigureAwait(false), token).ConfigureAwait(false);
                            TestAssert.True(roles.Items.Any(r => r.Name == "viewer" && r.Permissions.Contains("machines.read") && !r.Permissions.Contains("machines.relay.own")), "roles list");
                        }
                    }
                }),
                Cases.Async(suite, "SelectAndSwitch", "Several tenants need a single-use selection token; switching issues a new tenant-bound session and ends the old one", async (CancellationToken token) =>
                {
                    await using (ServerFixture f = await ServerFixture.StartAsync(token).ConfigureAwait(false))
                    {
                        await f.CreateVerifiedUserAsync(_Bob, _Password, token).ConfigureAwait(false);
                        await f.CreateVerifiedUserAsync(_Carol, _Password, token).ConfigureAwait(false);
                        LoginResponse bob = await f.MobileLoginAsync(_Bob, _Password, token).ConfigureAwait(false);
                        string bobHome = bob.Tenant!.TenantId;
                        TenantDto team;
                        using (HttpClient b = f.BearerClient(bob.AccessToken)) team = await TenancyFlows.CreateTeamAsync(b, "Studio", token).ConfigureAwait(false);
                        TestAssert.True(team.Role == "owner" && !team.IsPersonal, "team owner");
                        LoginResponse pick = await f.MobileLoginAsync(_Bob, _Password, token).ConfigureAwait(false);
                        TestAssert.True(pick.Status == LoginStatus.TenantSelectionRequired && String.IsNullOrEmpty(pick.AccessToken) && pick.Tenants.Count == 2 && pick.Tenants[0].IsPersonal, "selection step, personal first");
                        TestAssert.True(pick.TenantSelectionToken != null && pick.TenantSelectionToken.StartsWith("tsl_", StringComparison.Ordinal), "selection token");
                        using (HttpClient anon = f.BearerClient(null))
                        {
                            HttpResponseMessage selected = await anon.PostAsync("/v3.0/api/auth/tenant", ServerFixture.Json(new TenantSelectRequest { TenantSelectionToken = pick.TenantSelectionToken, TenantId = team.TenantId, Client = "mobile" }), token).ConfigureAwait(false);
                            TestAssert.Equal(HttpStatusCode.OK, selected.StatusCode, "selected");
                            LoginResponse inTeam = await ServerFixture.ReadAsync<LoginResponse>(selected, token).ConfigureAwait(false);
                            TestAssert.True(inTeam.Tenant!.TenantId == team.TenantId && !String.IsNullOrEmpty(inTeam.AccessToken), "session in the team");
                            TestAssert.Equal(HttpStatusCode.BadRequest, (await anon.PostAsync("/v3.0/api/auth/tenant", ServerFixture.Json(new TenantSelectRequest { TenantSelectionToken = pick.TenantSelectionToken, TenantId = team.TenantId }), token).ConfigureAwait(false)).StatusCode, "selection token is single use");
                            string carolHome = await TenancyFlows.HomeTenantAsync(f, _Carol, token).ConfigureAwait(false);
                            LoginResponse again = await f.MobileLoginAsync(_Bob, _Password, token).ConfigureAwait(false);
                            TestAssert.Equal(HttpStatusCode.Forbidden, (await anon.PostAsync("/v3.0/api/auth/tenant", ServerFixture.Json(new TenantSelectRequest { TenantSelectionToken = again.TenantSelectionToken, TenantId = carolHome }), token).ConfigureAwait(false)).StatusCode, "not a member");
                            using (HttpClient t = f.BearerClient(inTeam.AccessToken))
                            {
                                TestAssert.Equal(HttpStatusCode.OK, (await t.GetAsync("/v3.0/api/tenants/" + team.TenantId, token).ConfigureAwait(false)).StatusCode, "own tenant");
                                TestAssert.Equal(HttpStatusCode.NotFound, (await t.GetAsync("/v3.0/api/tenants/" + bobHome, token).ConfigureAwait(false)).StatusCode, "a team token is refused in the personal tenant");
                                LoginResponse home = await TenancyFlows.SwitchAsync(t, bobHome, token).ConfigureAwait(false);
                                TestAssert.True(home.Tenant!.TenantId == bobHome && home.AccessToken != inTeam.AccessToken, "switched");
                                TestAssert.Equal(HttpStatusCode.Unauthorized, (await t.GetAsync("/v3.0/api/auth/me", token).ConfigureAwait(false)).StatusCode, "old session ended");
                                using (HttpClient h = f.BearerClient(home.AccessToken))
                                {
                                    MeResponse me = await ServerFixture.ReadAsync<MeResponse>(await h.GetAsync("/v3.0/api/auth/me", token).ConfigureAwait(false), token).ConfigureAwait(false);
                                    TestAssert.Equal(bobHome, me.Tenant.TenantId, "new session tenant");
                                    TestAssert.Equal(HttpStatusCode.Forbidden, (await h.PostAsync("/v3.0/api/auth/tenant", ServerFixture.Json(new TenantSelectRequest { TenantId = carolHome }), token).ConfigureAwait(false)).StatusCode, "cannot switch into a stranger's tenant");
                                }
                            }
                        }

                        LoginResponse direct = await f.MobileLoginAsync(_Bob, _Password, token, team.TenantId).ConfigureAwait(false);
                        TestAssert.True(direct.Status == LoginStatus.Authenticated && direct.Tenant!.TenantId == team.TenantId, "login names the tenant");
                    }
                }),
                Cases.Async(suite, "Invitations", "Invitations are single use, expire, match the email, can be revoked, and are refused for personal tenants and without invitations.manage", async (CancellationToken token) =>
                {
                    await using (ServerFixture f = await ServerFixture.StartAsync(token).ConfigureAwait(false))
                    {
                        await f.CreateVerifiedUserAsync(_Bob, _Password, token).ConfigureAwait(false);
                        await f.CreateVerifiedUserAsync(_Carol, _Password, token).ConfigureAwait(false);
                        await f.CreateVerifiedUserAsync(_Dave, _Password, token).ConfigureAwait(false);
                        LoginResponse bobHome = await f.MobileLoginAsync(_Bob, _Password, token).ConfigureAwait(false);
                        TenantDto team;
                        using (HttpClient h = f.BearerClient(bobHome.AccessToken))
                        {
                            HttpResponseMessage personal = await h.PostAsync("/v3.0/api/tenants/" + bobHome.Tenant!.TenantId + "/invitations", ServerFixture.Json(new InvitationCreateRequest { Email = _Carol }), token).ConfigureAwait(false);
                            TestAssert.Equal(HttpStatusCode.Conflict, personal.StatusCode, "personal tenants are not shared");
                            team = await TenancyFlows.CreateTeamAsync(h, "Studio", token).ConfigureAwait(false);
                        }

                        LoginResponse bob = await f.MobileLoginAsync(_Bob, _Password, token, team.TenantId).ConfigureAwait(false);
                        using (HttpClient b = f.BearerClient(bob.AccessToken))
                        using (HttpClient c = f.BearerClient((await f.MobileLoginAsync(_Carol, _Password, token).ConfigureAwait(false)).AccessToken))
                        using (HttpClient d = f.BearerClient((await f.MobileLoginAsync(_Dave, _Password, token).ConfigureAwait(false)).AccessToken))
                        {
                            TestAssert.Equal(HttpStatusCode.BadRequest, (await b.PostAsync("/v3.0/api/tenants/" + team.TenantId + "/invitations", ServerFixture.Json(new InvitationCreateRequest { Email = _Carol, Role = "owner" }), token).ConfigureAwait(false)).StatusCode, "owner cannot be offered");
                            InvitationDto invitation = await TenancyFlows.InviteAsync(b, team.TenantId, _Carol, "member", token).ConfigureAwait(false);
                            TestAssert.True(invitation.Status == "pending" && invitation.TenantName == "Studio", "pending invitation");
                            TestAssert.Equal(HttpStatusCode.Conflict, (await b.PostAsync("/v3.0/api/tenants/" + team.TenantId + "/invitations", ServerFixture.Json(new InvitationCreateRequest { Email = _Carol }), token).ConfigureAwait(false)).StatusCode, "one pending invitation per email");
                            PagedResult<InvitationDto> inbox = await ServerFixture.ReadAsync<PagedResult<InvitationDto>>(await c.GetAsync("/v3.0/api/invitations", token).ConfigureAwait(false), token).ConfigureAwait(false);
                            TestAssert.True(inbox.Items.Count == 1 && inbox.Items[0].Id == invitation.Id && inbox.Items[0].TenantName == "Studio", "inbox");
                            TestAssert.Equal(0, (await ServerFixture.ReadAsync<PagedResult<InvitationDto>>(await d.GetAsync("/v3.0/api/invitations", token).ConfigureAwait(false), token).ConfigureAwait(false)).Items.Count, "another email sees nothing");
                            TestAssert.Equal(HttpStatusCode.NotFound, (await d.PostAsync("/v3.0/api/invitations/" + invitation.Id + "/accept", null, token).ConfigureAwait(false)).StatusCode, "wrong email");
                            TestAssert.Equal(HttpStatusCode.OK, (await c.PostAsync("/v3.0/api/invitations/" + invitation.Id + "/accept", null, token).ConfigureAwait(false)).StatusCode, "accepted");
                            TestAssert.Equal(HttpStatusCode.NotFound, (await c.PostAsync("/v3.0/api/invitations/" + invitation.Id + "/accept", null, token).ConfigureAwait(false)).StatusCode, "single use");
                            TestAssert.Equal(HttpStatusCode.Conflict, (await b.PostAsync("/v3.0/api/tenants/" + team.TenantId + "/invitations", ServerFixture.Json(new InvitationCreateRequest { Email = _Carol }), token).ConfigureAwait(false)).StatusCode, "already a member");

                            InvitationDto expiring = await TenancyFlows.InviteAsync(b, team.TenantId, _Dave, "viewer", token).ConfigureAwait(false);
                            Invitation stored = (await f.Server.Database.Invitations.ReadAsync(expiring.Id, token).ConfigureAwait(false))!;
                            stored.ExpiresUtc = DateTime.UtcNow.AddMinutes(-1);
                            await f.Server.Database.Invitations.UpdateAsync(stored, false, token).ConfigureAwait(false);
                            TestAssert.Equal(HttpStatusCode.NotFound, (await d.PostAsync("/v3.0/api/invitations/" + expiring.Id + "/accept", null, token).ConfigureAwait(false)).StatusCode, "expired");
                            PagedResult<InvitationDto> listed = await ServerFixture.ReadAsync<PagedResult<InvitationDto>>(await b.GetAsync("/v3.0/api/tenants/" + team.TenantId + "/invitations", token).ConfigureAwait(false), token).ConfigureAwait(false);
                            TestAssert.Equal("expired", listed.Items.Single(i => i.Id == expiring.Id).Status, "listed as expired");
                            InvitationDto revoked = await TenancyFlows.InviteAsync(b, team.TenantId, _Dave, "viewer", token).ConfigureAwait(false);
                            TestAssert.Equal(HttpStatusCode.NoContent, (await b.DeleteAsync("/v3.0/api/tenants/" + team.TenantId + "/invitations/" + revoked.Id, token).ConfigureAwait(false)).StatusCode, "revoked");
                            TestAssert.Equal(HttpStatusCode.NotFound, (await d.PostAsync("/v3.0/api/invitations/" + revoked.Id + "/accept", null, token).ConfigureAwait(false)).StatusCode, "revoked cannot be accepted");
                            InvitationDto declined = await TenancyFlows.InviteAsync(b, team.TenantId, _Dave, "viewer", token).ConfigureAwait(false);
                            TestAssert.Equal(HttpStatusCode.NoContent, (await d.PostAsync("/v3.0/api/invitations/" + declined.Id + "/decline", null, token).ConfigureAwait(false)).StatusCode, "declined");
                            string outbox = f.Settings.Email.File.Directory;
                            TestAssert.Equal(3, System.IO.Directory.GetFiles(outbox, "*.txt").Count(x => System.IO.File.ReadAllText(x).Contains("To: " + _Dave, StringComparison.OrdinalIgnoreCase) && System.IO.File.ReadAllText(x).Contains("Studio", StringComparison.Ordinal)), "each invitation emailed with the tenant name");

                            LoginResponse carol = await f.MobileLoginAsync(_Carol, _Password, token, team.TenantId).ConfigureAwait(false);
                            using (HttpClient cm = f.BearerClient(carol.AccessToken))
                            {
                                TestAssert.Equal(HttpStatusCode.Forbidden, (await cm.PostAsync("/v3.0/api/tenants/" + team.TenantId + "/invitations", ServerFixture.Json(new InvitationCreateRequest { Email = _Dave }), token).ConfigureAwait(false)).StatusCode, "members cannot invite");
                            }
                        }
                    }
                }),
                Cases.Async(suite, "RolesAndRemoval", "Role changes take effect at once, and removing a member ends their sessions in the tenant only", async (CancellationToken token) =>
                {
                    await using (ServerFixture f = await ServerFixture.StartAsync(token).ConfigureAwait(false))
                    {
                        await f.CreateVerifiedUserAsync(_Bob, _Password, token).ConfigureAwait(false);
                        await f.CreateVerifiedUserAsync(_Carol, _Password, token).ConfigureAwait(false);
                        TenantDto team;
                        using (HttpClient h = f.BearerClient((await f.MobileLoginAsync(_Bob, _Password, token).ConfigureAwait(false)).AccessToken)) team = await TenancyFlows.CreateTeamAsync(h, "Studio", token).ConfigureAwait(false);
                        using (HttpClient b = f.BearerClient((await f.MobileLoginAsync(_Bob, _Password, token, team.TenantId).ConfigureAwait(false)).AccessToken))
                        {
                            LoginResponse carol = await TenancyFlows.JoinAsync(f, b, team.TenantId, _Carol, _Password, "admin", token).ConfigureAwait(false);
                            string carolId = carol.User.Id;
                            LoginResponse carolHome = await f.MobileLoginAsync(_Carol, _Password, token, await TenancyFlows.HomeTenantAsync(f, _Carol, token).ConfigureAwait(false)).ConfigureAwait(false);
                            using (HttpClient c = f.BearerClient(carol.AccessToken))
                            using (HttpClient ch = f.BearerClient(carolHome.AccessToken))
                            {
                                PagedResult<MemberDto> members = await ServerFixture.ReadAsync<PagedResult<MemberDto>>(await c.GetAsync("/v3.0/api/tenants/" + team.TenantId + "/members", token).ConfigureAwait(false), token).ConfigureAwait(false);
                                TestAssert.True(members.TotalCount == 2 && members.Items.Any(m => m.Email == _Bob && m.Role == "owner"), "members");
                                TestAssert.Equal(HttpStatusCode.Forbidden, (await c.PutAsync("/v3.0/api/tenants/" + team.TenantId + "/members/" + BobId(members), ServerFixture.Json(new MemberRoleRequest { Role = "viewer" }), token).ConfigureAwait(false)).StatusCode, "admins cannot demote an owner");
                                HttpResponseMessage changed = await b.PutAsync("/v3.0/api/tenants/" + team.TenantId + "/members/" + carolId, ServerFixture.Json(new MemberRoleRequest { Role = "viewer" }), token).ConfigureAwait(false);
                                TestAssert.Equal("viewer", (await ServerFixture.ReadAsync<MemberDto>(changed, token).ConfigureAwait(false)).Role, "role changed");
                                PermissionsResponse now = await ServerFixture.ReadAsync<PermissionsResponse>(await c.GetAsync("/v3.0/api/auth/permissions", token).ConfigureAwait(false), token).ConfigureAwait(false);
                                TestAssert.True(now.Role == "viewer" && !now.Permissions.Contains("members.manage"), "takes effect at once");
                                TestAssert.Equal(HttpStatusCode.Forbidden, (await c.GetAsync("/v3.0/api/tenants/" + team.TenantId + "/invitations", token).ConfigureAwait(false)).StatusCode, "viewer refused");
                                PermissionsResponse seen = await ServerFixture.ReadAsync<PermissionsResponse>(await b.GetAsync("/v3.0/api/tenants/" + team.TenantId + "/members/" + carolId + "/permissions", token).ConfigureAwait(false), token).ConfigureAwait(false);
                                TestAssert.True(seen.UserId == carolId && seen.Role == "viewer", "member permissions");
                                TestAssert.Equal(HttpStatusCode.NoContent, (await b.DeleteAsync("/v3.0/api/tenants/" + team.TenantId + "/members/" + carolId, token).ConfigureAwait(false)).StatusCode, "removed");
                                TestAssert.Equal(HttpStatusCode.Unauthorized, (await c.GetAsync("/v3.0/api/auth/me", token).ConfigureAwait(false)).StatusCode, "team session ended");
                                TestAssert.Equal(HttpStatusCode.OK, (await ch.GetAsync("/v3.0/api/auth/me", token).ConfigureAwait(false)).StatusCode, "personal session kept");
                                LoginResponse after = await f.MobileLoginAsync(_Carol, _Password, token).ConfigureAwait(false);
                                TestAssert.True(after.Status == LoginStatus.Authenticated && after.Tenants.Count == 1, "one tenant left");
                            }
                        }
                    }
                }),
                Cases.Async(suite, "TransferAndLastOwner", "A tenant keeps an owner: the last owner cannot leave or step down until ownership is transferred; personal tenants never change hands", async (CancellationToken token) =>
                {
                    await using (ServerFixture f = await ServerFixture.StartAsync(token).ConfigureAwait(false))
                    {
                        await f.CreateVerifiedUserAsync(_Bob, _Password, token).ConfigureAwait(false);
                        await f.CreateVerifiedUserAsync(_Carol, _Password, token).ConfigureAwait(false);
                        LoginResponse home = await f.MobileLoginAsync(_Bob, _Password, token).ConfigureAwait(false);
                        TenantDto team;
                        using (HttpClient h = f.BearerClient(home.AccessToken))
                        {
                            string personal = home.Tenant!.TenantId;
                            TestAssert.Equal(HttpStatusCode.Conflict, (await h.PostAsync("/v3.0/api/tenants/" + personal + "/leave", null, token).ConfigureAwait(false)).StatusCode, "cannot leave personal");
                            TestAssert.Equal(HttpStatusCode.Conflict, (await h.SendAsync(new HttpRequestMessage(HttpMethod.Delete, "/v3.0/api/tenants/" + personal) { Content = ServerFixture.Json(new PasswordConfirmRequest { Password = _Password }) }, token).ConfigureAwait(false)).StatusCode, "cannot delete personal");
                            team = await TenancyFlows.CreateTeamAsync(h, "Studio", token).ConfigureAwait(false);
                        }

                        LoginResponse bob = await f.MobileLoginAsync(_Bob, _Password, token, team.TenantId).ConfigureAwait(false);
                        using (HttpClient b = f.BearerClient(bob.AccessToken))
                        {
                            string bobId = bob.User.Id;
                            HttpResponseMessage leave = await b.PostAsync("/v3.0/api/tenants/" + team.TenantId + "/leave", null, token).ConfigureAwait(false);
                            TestAssert.Equal(HttpStatusCode.Conflict, leave.StatusCode, "last owner cannot leave");
                            TestAssert.True((await leave.Content.ReadAsStringAsync(token).ConfigureAwait(false)).Contains("LastOwner", StringComparison.Ordinal), "LastOwner code");
                            TestAssert.Equal(HttpStatusCode.Conflict, (await b.PutAsync("/v3.0/api/tenants/" + team.TenantId + "/members/" + bobId, ServerFixture.Json(new MemberRoleRequest { Role = "admin" }), token).ConfigureAwait(false)).StatusCode, "last owner cannot step down");
                            User bobUser = (await f.Server.Database.Users.ReadByEmailAsync(_Bob, token).ConfigureAwait(false))!;
                            MuxCloud.Core.Exceptions.MuxCloudException? refused = null;
                            try { await f.Server.Accounts.DeleteUserAsync(bobUser, f.Server.Machines, token).ConfigureAwait(false); }
                            catch (MuxCloud.Core.Exceptions.MuxCloudException e) { refused = e; }
                            TestAssert.True(refused != null && MuxCloud.Server.Http.ErrorMapper.StatusCode(refused) == 409, "the last owner of a team cannot be deleted");
                            LoginResponse carol = await TenancyFlows.JoinAsync(f, b, team.TenantId, _Carol, _Password, "member", token).ConfigureAwait(false);
                            TestAssert.Equal(HttpStatusCode.NoContent, (await b.PostAsync("/v3.0/api/tenants/" + team.TenantId + "/transfer", ServerFixture.Json(new TenantTransferRequest { UserId = carol.User.Id }), token).ConfigureAwait(false)).StatusCode, "transferred");
                            PermissionsResponse mine = await ServerFixture.ReadAsync<PermissionsResponse>(await b.GetAsync("/v3.0/api/auth/permissions", token).ConfigureAwait(false), token).ConfigureAwait(false);
                            TestAssert.Equal("admin", mine.Role, "previous owner becomes admin");
                            TestAssert.Equal(HttpStatusCode.Forbidden, (await b.PostAsync("/v3.0/api/tenants/" + team.TenantId + "/transfer", ServerFixture.Json(new TenantTransferRequest { UserId = bobId }), token).ConfigureAwait(false)).StatusCode, "admins cannot transfer");
                            TestAssert.Equal(HttpStatusCode.NoContent, (await b.PostAsync("/v3.0/api/tenants/" + team.TenantId + "/leave", null, token).ConfigureAwait(false)).StatusCode, "now free to leave");
                            TestAssert.Equal(HttpStatusCode.Unauthorized, (await b.GetAsync("/v3.0/api/auth/me", token).ConfigureAwait(false)).StatusCode, "leaving ends the session");
                        }
                    }
                }),
                Cases.Async(suite, "InvitationLimit", "A user may send a set number of invitations in 7 days across tenants; revoking, deleting the team, and parallel requests do not get around it", async (CancellationToken token) =>
                {
                    await using (ServerFixture f = await ServerFixture.StartAsync(token).ConfigureAwait(false))
                    {
                        f.Server.Settings.Invitations.MaxPerUserPerWeek = 3;
                        await f.CreateVerifiedUserAsync(_Bob, _Password, token).ConfigureAwait(false);
                        TenantDto first;
                        TenantDto second;
                        using (HttpClient h = f.BearerClient((await f.MobileLoginAsync(_Bob, _Password, token).ConfigureAwait(false)).AccessToken))
                        {
                            first = await TenancyFlows.CreateTeamAsync(h, "First", token).ConfigureAwait(false);
                            second = await TenancyFlows.CreateTeamAsync(h, "Second", token).ConfigureAwait(false);
                        }

                        string bobId = (await f.Server.Database.Users.ReadByEmailAsync(_Bob, token).ConfigureAwait(false))!.Id;
                        using (HttpClient b = f.BearerClient((await f.MobileLoginAsync(_Bob, _Password, token, first.TenantId).ConfigureAwait(false)).AccessToken))
                        {
                            InvitationDto sent = await TenancyFlows.InviteAsync(b, first.TenantId, _Carol, "member", token).ConfigureAwait(false);
                            TestAssert.True(sent.InvitedByUserId == bobId && sent.InvitedByEmail == _Bob, "the response names the sender");
                            PagedResult<InvitationDto> listed = await ServerFixture.ReadAsync<PagedResult<InvitationDto>>(await b.GetAsync("/v3.0/api/tenants/" + first.TenantId + "/invitations", token).ConfigureAwait(false), token).ConfigureAwait(false);
                            TestAssert.Equal(_Bob, listed.Items.Single().InvitedByEmail, "the list names the sender");
                            TestAssert.Equal(HttpStatusCode.NoContent, (await b.DeleteAsync("/v3.0/api/tenants/" + first.TenantId + "/invitations/" + sent.Id, token).ConfigureAwait(false)).StatusCode, "revoked");
                            await TenancyFlows.InviteAsync(b, first.TenantId, _Dave, "member", token).ConfigureAwait(false);
                            TestAssert.Equal(HttpStatusCode.NoContent, (await b.SendAsync(new HttpRequestMessage(HttpMethod.Delete, "/v3.0/api/tenants/" + first.TenantId) { Content = ServerFixture.Json(new PasswordConfirmRequest { Password = _Password }) }, token).ConfigureAwait(false)).StatusCode, "team deleted");
                        }

                        List<Invitation> kept = (await f.Server.Database.Invitations.EnumerateForTenantAsync(first.TenantId, new ListQuery(), token).ConfigureAwait(false)).Items;
                        TestAssert.True(kept.Count == 2 && kept.All(i => i.InvitedByUserId == bobId && i.Email.Length == 0 && i.EmailNormalized.Length == 0 && i.Status == "revoked" && !i.Active), "the sender is kept, the invited address is not");
                        using (HttpClient b = f.BearerClient((await f.MobileLoginAsync(_Bob, _Password, token, second.TenantId).ConfigureAwait(false)).AccessToken))
                        {
                            HttpResponseMessage[] parallel = await Task.WhenAll(Enumerable.Range(0, 6).Select(i => b.PostAsync("/v3.0/api/tenants/" + second.TenantId + "/invitations", ServerFixture.Json(new InvitationCreateRequest { Email = "p" + i + "@example.com" }), token))).ConfigureAwait(false);
                            TestAssert.Equal(1, parallel.Count(r => r.StatusCode == HttpStatusCode.Created), "one left in the budget");
                            HttpResponseMessage refused = parallel.First(r => r.StatusCode != HttpStatusCode.Created);
                            TestAssert.Equal(HttpStatusCode.TooManyRequests, refused.StatusCode, "over the limit");
                            TestAssert.True((await refused.Content.ReadAsStringAsync(token).ConfigureAwait(false)).Contains("InvitationLimitReached", StringComparison.Ordinal), "error code");
                            TestAssert.True(refused.Headers.RetryAfter!.Delta!.Value.TotalDays > 6.9, "retry when the oldest leaves the window");
                            foreach (Invitation i in kept)
                            {
                                i.CreatedUtc = DateTime.UtcNow.AddDays(-8);
                                await f.Server.Database.Invitations.UpdateAsync(i, false, token).ConfigureAwait(false);
                            }

                            await TenancyFlows.InviteAsync(b, second.TenantId, _Carol, "member", token).ConfigureAwait(false);
                            TestAssert.Equal(0, await f.Server.Database.Invitations.DeleteOrphansBeforeAsync(DateTime.UtcNow.AddDays(-30), token).ConfigureAwait(false), "recent records stay");
                            TestAssert.Equal(2, await f.Server.Database.Invitations.DeleteOrphansBeforeAsync(DateTime.UtcNow.AddDays(-7), token).ConfigureAwait(false), "old records of the deleted team go, live invitations stay");
                        }
                    }
                }),
                Cases.Async(suite, "DeleteCascade", "Deleting a team tenant needs the owner's password and removes its machines, members, invitations, credentials, and sessions", async (CancellationToken token) =>
                {
                    await using (ServerFixture f = await ServerFixture.StartAsync(token).ConfigureAwait(false))
                    {
                        await f.CreateVerifiedUserAsync(_Bob, _Password, token).ConfigureAwait(false);
                        await f.CreateVerifiedUserAsync(_Carol, _Password, token).ConfigureAwait(false);
                        TenantDto team;
                        using (HttpClient h = f.BearerClient((await f.MobileLoginAsync(_Bob, _Password, token).ConfigureAwait(false)).AccessToken)) team = await TenancyFlows.CreateTeamAsync(h, "Studio", token).ConfigureAwait(false);
                        LoginResponse bob = await f.MobileLoginAsync(_Bob, _Password, token, team.TenantId).ConfigureAwait(false);
                        using (HttpClient b = f.BearerClient(bob.AccessToken))
                        {
                            LoginResponse carol = await TenancyFlows.JoinAsync(f, b, team.TenantId, _Carol, _Password, "member", token).ConfigureAwait(false);
                            await TenancyFlows.InviteAsync(b, team.TenantId, _Dave, "viewer", token).ConfigureAwait(false);
                            EnrollResponse machine = await f.EnrollAsync(_Bob, _Password, "studio", token, team.TenantId).ConfigureAwait(false);
                            TestAssert.True(machine.TenantId == team.TenantId && machine.TenantName == "Studio", "enrolled into the team");
                            TestAssert.Equal(HttpStatusCode.Created, (await b.PostAsync("/v3.0/api/account/credentials", ServerFixture.Json(new CredentialCreateRequest { Name = "ci" }), token).ConfigureAwait(false)).StatusCode, "credential");
                            TestAssert.Equal(HttpStatusCode.Unauthorized, (await b.SendAsync(new HttpRequestMessage(HttpMethod.Delete, "/v3.0/api/tenants/" + team.TenantId) { Content = ServerFixture.Json(new PasswordConfirmRequest { Password = "wrong password" }) }, token).ConfigureAwait(false)).StatusCode, "password checked");
                            using (HttpClient c = f.BearerClient(carol.AccessToken))
                            {
                                TestAssert.Equal(HttpStatusCode.Forbidden, (await c.SendAsync(new HttpRequestMessage(HttpMethod.Delete, "/v3.0/api/tenants/" + team.TenantId) { Content = ServerFixture.Json(new PasswordConfirmRequest { Password = _Password }) }, token).ConfigureAwait(false)).StatusCode, "members cannot delete");
                                TestAssert.Equal(HttpStatusCode.NoContent, (await b.SendAsync(new HttpRequestMessage(HttpMethod.Delete, "/v3.0/api/tenants/" + team.TenantId) { Content = ServerFixture.Json(new PasswordConfirmRequest { Password = _Password }) }, token).ConfigureAwait(false)).StatusCode, "deleted");
                                TestAssert.Equal(HttpStatusCode.Unauthorized, (await c.GetAsync("/v3.0/api/auth/me", token).ConfigureAwait(false)).StatusCode, "member sessions end");
                                TestAssert.Equal(HttpStatusCode.Unauthorized, (await b.GetAsync("/v3.0/api/auth/me", token).ConfigureAwait(false)).StatusCode, "owner session ends");
                            }

                            TestAssert.True(await f.Server.Database.Tenants.ReadAsync(team.TenantId, token).ConfigureAwait(false) == null, "tenant gone");
                            TestAssert.True(await f.Server.Database.Machines.ReadAsync(machine.MachineId, token).ConfigureAwait(false) == null, "machine gone");
                            TestAssert.Equal(0, (await f.Server.Database.Memberships.ListForTenantAsync(team.TenantId, token).ConfigureAwait(false)).Count, "memberships gone");
                            TestAssert.Equal(0L, (await f.Server.Database.Credentials.EnumerateAsync(team.TenantId, null, true, new ListQuery(), token).ConfigureAwait(false)).TotalCount, "credentials gone");
                            TestAssert.True((await f.Server.Database.Invitations.EnumerateForTenantAsync(team.TenantId, new ListQuery(), token).ConfigureAwait(false)).Items.All(i => i.Email.Length == 0 && i.Status != "pending"), "invitations closed and invited addresses erased");
                            TestAssert.True(await f.Server.Database.Users.ReadByEmailAsync(_Carol, token).ConfigureAwait(false) != null, "member users stay");
                            TestAssert.Equal(LoginStatus.Authenticated, (await f.MobileLoginAsync(_Bob, _Password, token).ConfigureAwait(false)).Status, "owner keeps the personal tenant");
                        }
                    }
                })
            });
        }

        #endregion

        #region Private-Methods

        private static string BobId(PagedResult<MemberDto> members)
        {
            return members.Items.Single(m => m.Email == _Bob).UserId;
        }

        #endregion
    }
}
