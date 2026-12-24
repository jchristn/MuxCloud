namespace MuxCloud.Core.Responses
{
    using System;
    using System.Collections.Generic;
    using System.Linq;
    using MuxCloud.Core.Authorization;
    using MuxCloud.Core.Models;

    /// <summary>
    /// Maps tenancy, authorization, and credential models to API DTOs.
    /// Thread safety: stateless.
    /// </summary>
    public static class TenancyDtoMapper
    {
        #region Public-Methods

        /// <summary>
        /// A membership with its tenant.
        /// </summary>
        /// <param name="tenant">Membership with tenant name.</param>
        /// <returns>DTO.</returns>
        /// <exception cref="ArgumentNullException">tenant is null.</exception>
        public static TenantDto ToDto(UserTenant tenant)
        {
            ArgumentNullException.ThrowIfNull(tenant);
            return new TenantDto
            {
                TenantId = tenant.Membership.TenantId,
                Name = tenant.TenantName,
                Role = tenant.Membership.Role,
                IsPersonal = tenant.IsPersonal,
                JoinedUtc = tenant.Membership.CreatedUtc
            };
        }

        /// <summary>
        /// The session's tenant as the caller sees it.
        /// </summary>
        /// <param name="access">Caller's effective permissions.</param>
        /// <param name="joinedUtc">When the caller joined.</param>
        /// <returns>DTO.</returns>
        /// <exception cref="ArgumentNullException">access is null.</exception>
        public static TenantDto ToDto(EffectivePermissions access, DateTime joinedUtc)
        {
            ArgumentNullException.ThrowIfNull(access);
            return new TenantDto { TenantId = access.TenantId, Name = access.TenantName, Role = access.Role, IsPersonal = access.IsPersonal, JoinedUtc = joinedUtc };
        }

        /// <summary>
        /// A member.
        /// </summary>
        /// <param name="member">Member.</param>
        /// <returns>DTO.</returns>
        /// <exception cref="ArgumentNullException">member is null.</exception>
        public static MemberDto ToDto(TenantMember member)
        {
            ArgumentNullException.ThrowIfNull(member);
            return new MemberDto
            {
                UserId = member.Membership.UserId,
                Email = member.Email,
                FirstName = member.FirstName,
                LastName = member.LastName,
                Role = member.Membership.Role,
                JoinedUtc = member.Membership.CreatedUtc
            };
        }

        /// <summary>
        /// An invitation.
        /// </summary>
        /// <param name="invitation">Invitation.</param>
        /// <param name="tenantName">Tenant name.</param>
        /// <param name="invitedByEmail">Sender's email, or null to leave it out.</param>
        /// <returns>DTO.</returns>
        /// <exception cref="ArgumentNullException">invitation is null.</exception>
        public static InvitationDto ToDto(Invitation invitation, string tenantName, string? invitedByEmail = null)
        {
            ArgumentNullException.ThrowIfNull(invitation);
            return new InvitationDto
            {
                Id = invitation.Id,
                TenantId = invitation.TenantId,
                TenantName = tenantName ?? String.Empty,
                Email = invitation.Email,
                Role = invitation.Role,
                Status = invitation.Status != "pending" || invitation.ExpiresUtc > DateTime.UtcNow ? invitation.Status : "expired",
                InvitedByUserId = invitation.InvitedByUserId,
                InvitedByEmail = invitedByEmail,
                ExpiresUtc = invitation.ExpiresUtc,
                AcceptedUtc = invitation.AcceptedUtc,
                CreatedUtc = invitation.CreatedUtc
            };
        }

        /// <summary>
        /// A credential, without its secret.
        /// </summary>
        /// <param name="credential">Credential.</param>
        /// <param name="secretLast4">Last four characters of the secret key.</param>
        /// <returns>DTO.</returns>
        /// <exception cref="ArgumentNullException">credential is null.</exception>
        public static CredentialDto ToDto(Credential credential, string secretLast4)
        {
            ArgumentNullException.ThrowIfNull(credential);
            return new CredentialDto
            {
                Id = credential.Id,
                TenantId = credential.TenantId,
                UserId = credential.UserId,
                Name = credential.Name,
                AccessKey = credential.AccessKey,
                SecretLast4 = secretLast4 ?? String.Empty,
                ExpiresUtc = credential.ExpiresUtc,
                LastUsedUtc = credential.LastUsedUtc,
                RevokedUtc = credential.RevokedUtc,
                CreatedUtc = credential.CreatedUtc
            };
        }

        /// <summary>
        /// Effective permissions.
        /// </summary>
        /// <param name="access">Effective permissions.</param>
        /// <returns>DTO.</returns>
        /// <exception cref="ArgumentNullException">access is null.</exception>
        public static PermissionsResponse ToDto(EffectivePermissions access)
        {
            ArgumentNullException.ThrowIfNull(access);
            return new PermissionsResponse
            {
                TenantId = access.TenantId,
                TenantName = access.TenantName,
                UserId = access.UserId,
                Role = access.Role,
                Permissions = Sorted(access.Allowed.Where(p => !access.Denied.Contains(p)))
            };
        }

        /// <summary>
        /// Every active role with the permissions it allows.
        /// </summary>
        /// <param name="roles">Roles.</param>
        /// <param name="grants">Grants of every role.</param>
        /// <returns>DTOs.</returns>
        /// <exception cref="ArgumentNullException">An argument is null.</exception>
        public static List<RoleDto> ToDtos(IEnumerable<Role> roles, IReadOnlyList<PermissionGrant> grants)
        {
            ArgumentNullException.ThrowIfNull(roles);
            ArgumentNullException.ThrowIfNull(grants);
            List<RoleDto> result = new List<RoleDto>();
            foreach (Role role in roles)
            {
                EffectivePermissions access = Services.AuthorizationService.Evaluate(new List<string> { role.Name }, grants);
                result.Add(new RoleDto { Name = role.Name, DisplayName = role.DisplayName, Description = role.Description, Scope = role.Scope, Permissions = Sorted(access.Allowed) });
            }

            return result;
        }

        #endregion

        #region Private-Methods

        private static List<string> Sorted(IEnumerable<string> values)
        {
            List<string> list = values.ToList();
            list.Sort(StringComparer.Ordinal);
            return list;
        }

        #endregion
    }
}
