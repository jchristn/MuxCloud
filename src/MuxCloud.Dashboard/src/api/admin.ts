import type { ApiClient } from './client';
import type {
  AdminMachineQuery,
  AdminSettings,
  AdminStats,
  AdminUserQuery,
  AdminUserUpdate,
  AuditQuery,
  AuditRecord,
  EntitlementOverride,
  EntitlementOverrideRequest,
  Machine,
  Page,
  PageQuery,
  Plan,
  PlanRequest,
  SettingsFieldInfo,
  User,
} from '../types';

const base = '/v3.0/api/admin';
const enc = encodeURIComponent;

/** Admin routes (REST_API.md "Admin"). Every route requires isAdmin. */
export const adminApi = {
  stats: (c: ApiClient) => c.get<AdminStats>(base + '/stats'),
  users: (c: ApiClient, query?: AdminUserQuery) => c.get<Page<User>>(base + '/users', { query }),
  user: (c: ApiClient, id: string) => c.get<User>(base + '/users/' + enc(id)),
  updateUser: (c: ApiClient, id: string, update: AdminUserUpdate) => c.put<User>(base + '/users/' + enc(id), update),
  deleteUser: (c: ApiClient, id: string) => c.delete<null>(base + '/users/' + enc(id)),
  /** Set a user's password. Sends no email and signs the user out everywhere. */
  setUserPassword: (c: ApiClient, id: string, password: string) =>
    c.put<null>(base + '/users/' + enc(id) + '/password', { password }),
  /** Email a user the standard password reset link. */
  sendPasswordReset: (c: ApiClient, id: string) =>
    c.post<{ accepted: boolean }>(base + '/users/' + enc(id) + '/password-reset', {}),
  machines: (c: ApiClient, query?: AdminMachineQuery) => c.get<Page<Machine>>(base + '/machines', { query }),
  plans: (c: ApiClient, query?: PageQuery) => c.get<Page<Plan>>(base + '/plans', { query }),
  createPlan: (c: ApiClient, plan: PlanRequest) => c.post<Plan>(base + '/plans', plan),
  updatePlan: (c: ApiClient, id: string, plan: PlanRequest) => c.put<Plan>(base + '/plans/' + enc(id), plan),
  overrides: (c: ApiClient, accountId: string, query?: PageQuery) =>
    c.get<Page<EntitlementOverride>>(base + '/accounts/' + enc(accountId) + '/overrides', { query }),
  createOverride: (c: ApiClient, accountId: string, request: EntitlementOverrideRequest) =>
    c.post<EntitlementOverride>(base + '/accounts/' + enc(accountId) + '/overrides', request),
  deleteOverride: (c: ApiClient, accountId: string, id: string) =>
    c.delete<null>(base + '/accounts/' + enc(accountId) + '/overrides/' + enc(id)),
  // The audit store is tenant-scoped at /v3.0/api/audit; a system administrator sees every tenant there.
  audit: (c: ApiClient, query?: AuditQuery) => c.get<Page<AuditRecord>>('/v3.0/api/audit', { query }),
  settings: (c: ApiClient) => c.get<AdminSettings>(base + '/settings'),
  /** Change any subset of settings. 400 carries per-field `errors`; secrets sent as masks are kept. */
  updateSettings: (c: ApiClient, patch: Record<string, unknown>) => c.put<AdminSettings>(base + '/settings', patch),
  settingsFields: (c: ApiClient) => c.get<SettingsFieldInfo[]>(base + '/settings/fields'),
  /** 202, then the server drains and exits so its supervisor starts it again. */
  restart: (c: ApiClient) => c.post<{ accepted: boolean }>(base + '/restart', {}),
  testEmail: (c: ApiClient, to: string) => c.post<unknown>(base + '/email/test', { to }),
};
