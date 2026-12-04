import type { ApiClient } from './client';
import type {
  Invitation,
  InvitationRequest,
  Member,
  Page,
  PageQuery,
  PermissionsResponse,
  Role,
  RoleName,
  TenantSummary,
} from '../types';

const tenants = '/v3.0/api/tenants';
const enc = encodeURIComponent;
const one = (id: string) => tenants + '/' + enc(id);

/** Tenant, member, invitation, and role routes (REST_API.md "Tenants"). `/tenants/{id}` acts on the session's tenant. */
export const tenancyApi = {
  /** The caller's tenants, personal first. */
  list: (c: ApiClient, query?: PageQuery) => c.get<Page<TenantSummary>>(tenants, { query }),
  create: (c: ApiClient, name: string) => c.post<TenantSummary>(tenants, { name }),
  get: (c: ApiClient, id: string) => c.get<TenantSummary>(one(id)),
  rename: (c: ApiClient, id: string, name: string) => c.put<TenantSummary>(one(id), { name }),
  /** Owner only, password confirmed; deletes the tenant and everything in it. */
  remove: (c: ApiClient, id: string, password: string) => c.delete<null>(one(id), { password }),
  /** The member becomes owner and the caller becomes admin. */
  transfer: (c: ApiClient, id: string, userId: string) => c.post<null>(one(id) + '/transfer', { userId }),
  leave: (c: ApiClient, id: string) => c.post<null>(one(id) + '/leave', {}),
  members: (c: ApiClient, id: string, query?: PageQuery) => c.get<Page<Member>>(one(id) + '/members', { query }),
  setRole: (c: ApiClient, id: string, userId: string, role: RoleName) =>
    c.put<Member>(one(id) + '/members/' + enc(userId), { role }),
  removeMember: (c: ApiClient, id: string, userId: string) => c.delete<null>(one(id) + '/members/' + enc(userId)),
  memberPermissions: (c: ApiClient, id: string, userId: string) =>
    c.get<PermissionsResponse>(one(id) + '/members/' + enc(userId) + '/permissions'),
  invitations: (c: ApiClient, id: string, query?: PageQuery) =>
    c.get<Page<Invitation>>(one(id) + '/invitations', { query }),
  invite: (c: ApiClient, id: string, request: InvitationRequest) =>
    c.post<Invitation>(one(id) + '/invitations', request),
  revokeInvitation: (c: ApiClient, id: string, invitationId: string) =>
    c.delete<null>(one(id) + '/invitations/' + enc(invitationId)),
  /** Pending invitations to the caller's email, in any tenant. */
  inbox: (c: ApiClient, query?: PageQuery) => c.get<Page<Invitation>>('/v3.0/api/invitations', { query }),
  accept: (c: ApiClient, invitationId: string) =>
    c.post<TenantSummary>('/v3.0/api/invitations/' + enc(invitationId) + '/accept', {}),
  decline: (c: ApiClient, invitationId: string) =>
    c.post<null>('/v3.0/api/invitations/' + enc(invitationId) + '/decline', {}),
  roles: (c: ApiClient, query?: PageQuery) => c.get<Page<Role>>('/v3.0/api/roles', { query }),
};
