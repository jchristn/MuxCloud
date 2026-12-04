namespace MuxCloud.Core.Services
{
    using System;
    using System.Threading;
    using System.Threading.Tasks;
    using MuxCloud.Core.Database;
    using MuxCloud.Core.Exceptions;
    using MuxCloud.Core.Models;
    using MuxCloud.Core.Security;

    /// <summary>
    /// API key credentials: an access key (access_...) and a secret key (secret_...) that act as one user in one tenant
    /// with that user's role there. The secret is shown once and stored encrypted (signed requests need it to verify the
    /// HMAC); listings show only its last four characters.
    /// Thread safety: safe to call concurrently.
    /// </summary>
    public class CredentialService
    {
        #region Public-Members

        /// <summary>
        /// Most live credentials per user per tenant.
        /// </summary>
        public const int MaxPerUser = 25;

        #endregion

        #region Private-Members

        private readonly DatabaseDriverBase _Db;
        private readonly TokenProtector _Protector;
        private readonly SessionService _Sessions;
        private readonly AuditService _Audit;
        private static readonly TimeSpan _TouchInterval = TimeSpan.FromMinutes(1);

        #endregion

        #region Constructors-and-Factories

        /// <summary>
        /// Instantiate.
        /// </summary>
        /// <param name="db">Database.</param>
        /// <param name="protector">Encrypts secret keys.</param>
        /// <param name="sessions">Builds the principal a credential acts as.</param>
        /// <param name="audit">Audit service.</param>
        /// <exception cref="ArgumentNullException">An argument is null.</exception>
        public CredentialService(DatabaseDriverBase db, TokenProtector protector, SessionService sessions, AuditService audit)
        {
            ArgumentNullException.ThrowIfNull(db);
            ArgumentNullException.ThrowIfNull(protector);
            ArgumentNullException.ThrowIfNull(sessions);
            ArgumentNullException.ThrowIfNull(audit);
            _Db = db;
            _Protector = protector;
            _Sessions = sessions;
            _Audit = audit;
        }

        #endregion

        #region Public-Methods

        /// <summary>
        /// Create a credential for the caller in the session's tenant.
        /// </summary>
        /// <param name="principal">Caller.</param>
        /// <param name="name">Name, 1 to 100 characters.</param>
        /// <param name="expiresUtc">Expiry, or null for none; must be in the future.</param>
        /// <param name="sourceIp">Requester IP.</param>
        /// <param name="token">Cancellation token.</param>
        /// <returns>The credential and its secret key.</returns>
        /// <exception cref="ArgumentNullException">principal is null.</exception>
        /// <exception cref="MuxCloudException">400 for a bad name or expiry, 409 beyond <see cref="MaxPerUser"/>.</exception>
        public async Task<CredentialCreated> CreateAsync(AuthenticatedPrincipal principal, string? name, DateTime? expiresUtc, string? sourceIp, CancellationToken token = default)
        {
            ArgumentNullException.ThrowIfNull(principal);
            string trimmed = (name ?? String.Empty).Trim();
            if (trimmed.Length < 1 || trimmed.Length > 100) throw InvalidInputException.ForField("name", "Length", "name must be 1 to 100 characters.");
            if (expiresUtc.HasValue && expiresUtc.Value.ToUniversalTime() <= DateTime.UtcNow) throw InvalidInputException.ForField("expiresUtc", "Past", "expiresUtc must be in the future.");
            PagedResult<Credential> live = await _Db.Credentials.EnumerateAsync(principal.TenantId, principal.User.Id, false, new ListQuery { PageSize = 1 }, token).ConfigureAwait(false);
            if (live.TotalCount >= MaxPerUser) throw new ConflictException("You have the maximum of " + MaxPerUser + " API keys in this tenant. Revoke one first.");
            string secret = SecretHash.CreateToken(Constants.SecretKeyPrefix);
            Credential credential = new Credential
            {
                TenantId = principal.TenantId,
                UserId = principal.User.Id,
                Name = trimmed,
                AccessKey = SecretHash.CreateToken(Constants.AccessKeyPrefix, 24),
                SecretEncrypted = _Protector.EncryptSecret(secret),
                ExpiresUtc = expiresUtc?.ToUniversalTime()
            };
            await _Db.Credentials.CreateAsync(credential, token).ConfigureAwait(false);
            await _Audit.WriteAsync("credential.create", "success", principal.TenantId, principal.User.Id, "credential", credential.Id, sourceIp, trimmed, token).ConfigureAwait(false);
            return new CredentialCreated { Credential = credential, SecretKey = secret };
        }

        /// <summary>
        /// A page of the caller's live credentials in the session's tenant.
        /// </summary>
        /// <param name="principal">Caller.</param>
        /// <param name="query">Paging, sort, and time range.</param>
        /// <param name="token">Cancellation token.</param>
        /// <returns>Page.</returns>
        /// <exception cref="ArgumentNullException">principal is null.</exception>
        public Task<PagedResult<Credential>> ListAsync(AuthenticatedPrincipal principal, ListQuery query, CancellationToken token = default)
        {
            ArgumentNullException.ThrowIfNull(principal);
            return _Db.Credentials.EnumerateAsync(principal.TenantId, principal.User.Id, false, query, token);
        }

        /// <summary>
        /// Read one of the caller's credentials in the session's tenant.
        /// </summary>
        /// <param name="principal">Caller.</param>
        /// <param name="id">Credential.</param>
        /// <param name="token">Cancellation token.</param>
        /// <returns>Credential.</returns>
        /// <exception cref="ArgumentNullException">principal is null.</exception>
        /// <exception cref="MuxCloudException">404 when it is not the caller's in this tenant.</exception>
        public async Task<Credential> ReadAsync(AuthenticatedPrincipal principal, string? id, CancellationToken token = default)
        {
            ArgumentNullException.ThrowIfNull(principal);
            Credential? credential = String.IsNullOrWhiteSpace(id) ? null : await _Db.Credentials.ReadAsync(id, token).ConfigureAwait(false);
            if (credential == null || credential.TenantId != principal.TenantId || credential.UserId != principal.User.Id) throw new ResourceNotFoundException("Credential");
            return credential;
        }

        /// <summary>
        /// Revoke a credential: it stops working at once.
        /// </summary>
        /// <param name="credential">Credential.</param>
        /// <param name="actorUserId">Who revoked it.</param>
        /// <param name="sourceIp">Requester IP.</param>
        /// <param name="token">Cancellation token.</param>
        /// <returns>Task.</returns>
        /// <exception cref="ArgumentNullException">credential is null.</exception>
        public async Task RevokeAsync(Credential credential, string actorUserId, string? sourceIp, CancellationToken token = default)
        {
            ArgumentNullException.ThrowIfNull(credential);
            if (credential.RevokedUtc != null) return;
            credential.RevokedUtc = DateTime.UtcNow;
            credential.Active = false;
            await _Db.Credentials.UpdateAsync(credential, token).ConfigureAwait(false);
            await _Audit.WriteAsync("credential.revoke", "success", credential.TenantId, actorUserId, "credential", credential.Id, sourceIp, null, token).ConfigureAwait(false);
        }

        /// <summary>
        /// The last four characters of a credential's secret key, for display.
        /// </summary>
        /// <param name="credential">Credential.</param>
        /// <returns>Last four characters, or empty when the secret cannot be read.</returns>
        /// <exception cref="ArgumentNullException">credential is null.</exception>
        public string SecretLast4(Credential credential)
        {
            ArgumentNullException.ThrowIfNull(credential);
            string? secret = _Protector.DecryptSecret(credential.SecretEncrypted);
            return secret == null || secret.Length < 4 ? String.Empty : secret.Substring(secret.Length - 4);
        }

        /// <summary>
        /// Authenticate a request by access key. The caller supplies the check of the secret (equality for the direct
        /// headers, the HMAC for a signed request). A live credential of an active member of an active tenant yields a
        /// principal whose session is transient and carries the credential's identifier.
        /// </summary>
        /// <param name="accessKey">Access key.</param>
        /// <param name="verify">Returns true when the request proves the secret key.</param>
        /// <param name="token">Cancellation token.</param>
        /// <returns>Principal, or null.</returns>
        /// <exception cref="ArgumentNullException">verify is null.</exception>
        public async Task<AuthenticatedPrincipal?> AuthenticateAsync(string? accessKey, Func<string, bool> verify, CancellationToken token = default)
        {
            ArgumentNullException.ThrowIfNull(verify);
            if (String.IsNullOrWhiteSpace(accessKey) || accessKey.Length > 128) return null;
            Credential? credential = await _Db.Credentials.ReadByAccessKeyAsync(accessKey.Trim(), token).ConfigureAwait(false);
            DateTime now = DateTime.UtcNow;
            if (credential == null || !credential.Active || credential.RevokedUtc != null || (credential.ExpiresUtc.HasValue && credential.ExpiresUtc.Value <= now)) return null;
            string? secret = _Protector.DecryptSecret(credential.SecretEncrypted);
            if (secret == null || !verify(secret)) return null;
            AuthSession session = new AuthSession
            {
                Id = credential.Id,
                TenantId = credential.TenantId,
                UserId = credential.UserId,
                AuthScheme = "Credential",
                Client = "api",
                PrincipalType = "Credential",
                RefreshExpiresUtc = credential.ExpiresUtc ?? DateTime.MaxValue,
                AccessExpiresUtc = credential.ExpiresUtc ?? DateTime.MaxValue,
                LastUsedUtc = now
            };
            AuthenticatedPrincipal? principal = await _Sessions.PrincipalForAsync(session, token).ConfigureAwait(false);
            if (principal == null) return null;
            session.AccountId = principal.AccountId;
            principal.Credential = credential;
            if (credential.LastUsedUtc == null || now - credential.LastUsedUtc.Value > _TouchInterval)
            {
                credential.LastUsedUtc = now;
                await _Db.Credentials.TouchAsync(credential.Id, now, token).ConfigureAwait(false);
            }

            return principal;
        }

        #endregion
    }
}
