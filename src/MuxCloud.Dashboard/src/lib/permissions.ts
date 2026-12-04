import type { Machine } from '../types';

/**
 * Permission names (REST_API.md "Tenants and permissions"). The server is the authority; clients use these only to
 * decide what to show. Shared with the mobile app.
 */
export const Permissions = {
  TenantRead: 'tenant.read',
  TenantManage: 'tenant.manage',
  TenantDelete: 'tenant.delete',
  TenantTransfer: 'tenant.transfer',
  MembersRead: 'members.read',
  MembersManage: 'members.manage',
  InvitationsManage: 'invitations.manage',
  MachinesRead: 'machines.read',
  MachinesEnroll: 'machines.enroll',
  MachinesRelayOwn: 'machines.relay.own',
  MachinesRelayAny: 'machines.relay.any',
  MachinesManageOwn: 'machines.manage.own',
  MachinesManage: 'machines.manage',
  BillingRead: 'billing.read',
  BillingManage: 'billing.manage',
  CredentialsOwn: 'credentials.own',
  DevicesOwn: 'devices.own',
  AuditRead: 'audit.read',
  AuditDelete: 'audit.delete',
  RequestsRead: 'requests.read',
  RequestsDelete: 'requests.delete',
  SystemAdmin: 'system.admin',
} as const;

export type Permission = (typeof Permissions)[keyof typeof Permissions];

/** Roles a tenant member can be given, most powerful first. */
export const TENANT_ROLES = ['owner', 'admin', 'member', 'viewer'] as const;

/** Roles an invitation can carry (an owner is made by transfer, not by invitation). */
export const INVITABLE_ROLES = ['admin', 'member', 'viewer'] as const;

/** Whether a permission list (GET /v3.0/api/auth/permissions) grants a permission. */
export function can(permissions: readonly string[] | null | undefined, permission: string): boolean {
  return !!permissions && permissions.includes(permission);
}

/** Whether a permission list grants any of several permissions. */
export function canAny(permissions: readonly string[] | null | undefined, ...wanted: string[]): boolean {
  return wanted.some((permission) => can(permissions, permission));
}

/** Whether the caller may rename, revoke, or remove a machine: any machine, or one they enrolled. */
export function canManageMachine(
  permissions: readonly string[] | null | undefined,
  machine: Pick<Machine, 'userId'>,
  userId: string | null | undefined,
): boolean {
  if (can(permissions, Permissions.MachinesManage)) return true;
  return !!userId && machine.userId === userId && can(permissions, Permissions.MachinesManageOwn);
}

/** Whether the caller may open a machine through the relay: any machine, or one they enrolled. */
export function canRelayMachine(
  permissions: readonly string[] | null | undefined,
  machine: Pick<Machine, 'userId'>,
  userId: string | null | undefined,
): boolean {
  if (can(permissions, Permissions.MachinesRelayAny)) return true;
  return !!userId && machine.userId === userId && can(permissions, Permissions.MachinesRelayOwn);
}
