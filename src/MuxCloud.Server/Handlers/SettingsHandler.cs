namespace MuxCloud.Server.Handlers
{
    using System;
    using System.Collections.Generic;
    using System.Linq;
    using System.Text.Json;
    using System.Threading.Tasks;
    using MuxCloud.Core.Exceptions;
    using MuxCloud.Core.Models;
    using MuxCloud.Core.Responses;
    using MuxCloud.Core.Settings;
    using MuxCloud.Server.Http;
    using WatsonWebserver.Core;

    /// <summary>
    /// Runtime settings: read, field metadata, update, and restart. Every route requires a system administrator.
    /// </summary>
    public class SettingsHandler
    {
        #region Private-Members

        private readonly MuxCloudServer _Server;

        #endregion

        #region Constructors-and-Factories

        /// <summary>
        /// Instantiate.
        /// </summary>
        /// <param name="server">Server.</param>
        /// <exception cref="ArgumentNullException">server is null.</exception>
        public SettingsHandler(MuxCloudServer server)
        {
            _Server = server ?? throw new ArgumentNullException(nameof(server));
        }

        #endregion

        #region Public-Methods

        /// <summary>
        /// GET /v3.0/api/admin/settings.
        /// </summary>
        /// <param name="ctx">HTTP context.</param>
        /// <param name="rc">Request context.</param>
        /// <returns>Task.</returns>
        public Task GetAsync(HttpContextBase ctx, RequestContext rc)
        {
            Api.RequireAdmin(rc);
            return Api.SendJsonAsync(ctx, rc, 200, _Server.RuntimeSettings.Snapshot());
        }

        /// <summary>
        /// GET /v3.0/api/admin/settings/fields.
        /// </summary>
        /// <param name="ctx">HTTP context.</param>
        /// <param name="rc">Request context.</param>
        /// <returns>Task.</returns>
        public Task FieldsAsync(HttpContextBase ctx, RequestContext rc)
        {
            Api.RequireAdmin(rc);
            return Api.SendJsonAsync(ctx, rc, 200, _Server.RuntimeSettings.Fields());
        }

        /// <summary>
        /// PUT /v3.0/api/admin/settings. Answers 400 ValidationFailed with per-field errors, or 200 with the saved
        /// settings and the changed paths.
        /// </summary>
        /// <param name="ctx">HTTP context.</param>
        /// <param name="rc">Request context.</param>
        /// <returns>Task.</returns>
        /// <exception cref="MuxCloudException">400 without a body, 400 ValidationFailed with per-field errors; 409 SettingsNotWritable.</exception>
        public async Task UpdateAsync(HttpContextBase ctx, RequestContext rc)
        {
            AuthenticatedPrincipal admin = Api.RequireAdmin(rc);
            string body = ctx.Request.DataAsString ?? String.Empty;
            if (String.IsNullOrWhiteSpace(body)) throw new InvalidInputException("A settings object is required.");
            SettingsUpdate update;
            using (JsonDocument document = JsonDocument.Parse(body))
            {
                update = await _Server.RuntimeSettings.UpdateAsync(document.RootElement, ctx.Token).ConfigureAwait(false);
            }

            if (!update.IsValid)
            {
                string message = update.Errors.Count == 1 ? update.Errors[0].Message : update.Errors.Count + " settings are invalid.";
                List<FieldError> errors = update.Errors.Select(e => new FieldError { Field = e.Field, Code = e.Code, Message = e.Message }).ToList();
                throw new InvalidInputException(ErrorCodes.ValidationFailed, message) { Errors = errors };
            }

            if (update.Changes.Count > 0)
            {
                string changed = String.Join(",", update.Changes.Select(c => c.Field.Path));
                _Server.Log("settings changed by " + admin.User.Id + ": " + changed);
                await _Server.Audit.WriteAsync("admin.settings.update", "success", admin.User.TenantId, admin.User.Id, "settings", null, rc.SourceIp, changed, ctx.Token).ConfigureAwait(false);
            }

            AdminSettingsResponse response = _Server.RuntimeSettings.Snapshot();
            response.Changed = update.Changes.Select(c => c.Field.Path).ToList();
            await Api.SendJsonAsync(ctx, rc, 200, response).ConfigureAwait(false);
        }

        /// <summary>
        /// POST /v3.0/api/admin/restart. Drains tunnels and exits so the supervisor starts the server again.
        /// </summary>
        /// <param name="ctx">HTTP context.</param>
        /// <param name="rc">Request context.</param>
        /// <returns>Task.</returns>
        /// <exception cref="ConflictException">409 RestartUnavailable when the host cannot restart the server.</exception>
        public async Task RestartAsync(HttpContextBase ctx, RequestContext rc)
        {
            AuthenticatedPrincipal admin = Api.RequireAdmin(rc);
            if (!_Server.RuntimeSettings.RestartAvailable) throw new ConflictException(ErrorCodes.RestartUnavailable, "This server's host cannot restart it. Restart it from the command line or your orchestrator.");
            await _Server.Audit.WriteAsync("admin.restart", "success", admin.User.TenantId, admin.User.Id, "server", _Server.Settings.Server.NodeId, rc.SourceIp, null, ctx.Token).ConfigureAwait(false);
            _Server.Log("restart requested by " + admin.User.Id);
            await Api.SendJsonAsync(ctx, rc, 202, new AcceptedResponse { Accepted = true }).ConfigureAwait(false);
            _Server.RuntimeSettings.RequestRestart();
        }

        #endregion
    }
}
