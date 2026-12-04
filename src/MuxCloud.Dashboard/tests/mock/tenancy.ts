import type { Request, Route } from '@playwright/test';
import {
  auditRecords,
  credentials,
  inbox,
  invitations,
  iso,
  members,
  page,
  personalTenant,
  roles,
  teamTenant,
} from './fixtures';
import { json, noContent } from './http';

/** Mutable server state the tenancy and security routes share within one test. */
type CredentialRow = Omit<(typeof credentials)[number], 'expiresUtc' | 'lastUsedUtc' | 'revokedUtc'> & {
  expiresUtc: string | null;
  lastUsedUtc: string | null;
  revokedUtc: string | null;
};

export interface TenancyState {
  tenant: typeof personalTenant;
  mfaEnabled: boolean;
  mfaPending: boolean;
  audit: typeof auditRecords;
  credentials: CredentialRow[];
}

/**
 * Tenants, members, invitations, roles, API key credentials, MFA, and audit routes. Returns undefined when the
 * request is not one of these routes.
 */
export function tenancyRoute(route: Route, request: Request, url: URL, state: TenancyState): Promise<void> | undefined {
  const path = url.pathname;
  const method = request.method();
  const body = () => (request.postData() ? (request.postDataJSON() as Record<string, string>) : {});

  if (path === '/v3.0/api/tenants' && method === 'GET')
    return json(route, 200, page([personalTenant, teamTenant], url));
  if (path === '/v3.0/api/tenants' && method === 'POST') {
    const name = body().name;
    if (!name?.trim())
      return json(route, 400, {
        code: 'BadRequest',
        message: 'name is required.',
        field: 'name',
        detailCode: 'Required',
      });
    return json(route, 201, { ...teamTenant, tenantId: 'ten_01JDNEW00000000000000000', name });
  }
  const tenant = /^\/v3\.0\/api\/tenants\/([^/]+)(\/.*)?$/.exec(path);
  if (tenant) {
    const rest = tenant[2] ?? '';
    if (decodeURIComponent(tenant[1]) !== state.tenant.tenantId) return json(route, 404, { code: 'NotFound' });
    if (rest === '' && method === 'PUT') {
      const name = body().name ?? '';
      if (name.length > 100)
        return json(route, 400, {
          code: 'BadRequest',
          message: 'name must be at most 100 characters.',
          field: 'name',
          detailCode: 'TooLong',
          args: { max: '100' },
        });
      state.tenant = { ...state.tenant, name };
      return json(route, 200, state.tenant);
    }
    if (rest === '' && method === 'DELETE') return noContent(route);
    if (rest === '') return json(route, 200, state.tenant);
    if (rest === '/members') return json(route, 200, page(members, url));
    if (rest === '/invitations' && method === 'GET') return json(route, 200, page(invitations, url));
    if (rest === '/invitations' && method === 'POST') {
      const invite = body();
      if (invite.email === 'taken@example.com')
        return json(route, 409, { code: 'Conflict', message: 'There is already a pending invitation.' });
      return json(route, 201, { ...invitations[0], id: 'inv_new', email: invite.email, role: invite.role });
    }
    const member = /^\/members\/([^/]+)(\/permissions)?$/.exec(rest);
    if (member && member[2]) return json(route, 200, { permissions: ['tenant.read', 'members.read', 'machines.read'] });
    if (member && method === 'PUT') {
      const found = members.find((m) => m.userId === member[1]);
      if (found?.role === 'owner')
        return json(route, 409, { code: 'LastOwner', message: 'A tenant always keeps at least one owner.' });
      return json(route, 200, { ...found, role: body().role });
    }
    return noContent(route);
  }
  if (path === '/v3.0/api/invitations') return json(route, 200, page(inbox, url));
  if (/^\/v3\.0\/api\/invitations\/[^/]+\/accept$/.test(path))
    return json(route, 200, { ...teamTenant, tenantId: inbox[0].tenantId, name: inbox[0].tenantName, role: 'viewer' });
  if (/^\/v3\.0\/api\/invitations\/[^/]+\/decline$/.test(path)) return noContent(route);
  if (path === '/v3.0/api/roles') return json(route, 200, page(roles, url));

  if (path === '/v3.0/api/account/credentials' && method === 'GET')
    return json(route, 200, page(state.credentials, url));
  if (path === '/v3.0/api/account/credentials' && method === 'POST') {
    const request = body();
    if (!request.name?.trim())
      return json(route, 400, {
        code: 'BadRequest',
        message: 'name is required.',
        errors: [{ field: 'name', code: 'Required', message: 'name is required.' }],
      });
    const credential: CredentialRow = {
      ...credentials[0],
      id: 'crd_new',
      name: request.name,
      accessKey: 'mck_NEWKEY01',
      secretLast4: 'Wq7e',
      lastUsedUtc: null,
      createdUtc: iso(0),
    };
    state.credentials = [credential, ...state.credentials];
    return json(route, 201, { credential, secretKey: 'mcs_secret_value_shown_once_Wq7e' });
  }
  const credential = /^\/v3\.0\/api\/(account|admin)\/credentials\/([^/]+)$/.exec(path);
  if (credential && method === 'DELETE') {
    state.credentials = state.credentials.map((c) => (c.id === credential[2] ? { ...c, revokedUtc: iso(0) } : c));
    return noContent(route);
  }
  if (path === '/v3.0/api/admin/credentials') return json(route, 200, page(state.credentials, url));

  if (path === '/v3.0/api/account/mfa')
    return json(route, 200, {
      enabled: state.mfaEnabled,
      pending: state.mfaPending,
      recoveryCodesRemaining: state.mfaEnabled ? 8 : 0,
    });
  if (path === '/v3.0/api/account/mfa/enroll') {
    if (body().password !== 'correct horse')
      return json(route, 401, { code: 'InvalidCredentials', message: 'The password is not right.' });
    state.mfaPending = true;
    return json(route, 200, {
      secret: 'JBSWY3DPEHPK3PXP',
      otpauthUri: 'otpauth://totp/Mux%20Cloud:ada?secret=JBSWY3DPEHPK3PXP',
    });
  }
  if (path === '/v3.0/api/account/mfa/confirm' || path === '/v3.0/api/account/mfa/recovery-codes') {
    if (body().code === '000000')
      return json(route, 400, { code: 'InvalidMfaCode', message: 'The code is not right.', field: 'code' });
    state.mfaEnabled = true;
    state.mfaPending = false;
    return json(route, 200, {
      recoveryCodes: Array.from({ length: 10 }, (_, i) => 'abcd' + i + '-' + String(10000 + i * 1111)),
    });
  }
  if (path === '/v3.0/api/account/mfa/disable') {
    state.mfaEnabled = false;
    return noContent(route);
  }
  if (/^\/v3\.0\/api\/admin\/users\/[^/]+\/mfa$/.test(path)) return noContent(route);

  if (path === '/v3.0/api/audit' && method === 'DELETE') return json(route, 200, { deletedCount: state.audit.length });
  if (path === '/v3.0/api/audit') {
    let items = state.audit;
    for (const key of ['eventType', 'result', 'userId', 'sourceIp'] as const) {
      const value = url.searchParams.get(key);
      if (value) items = items.filter((r) => (r as Record<string, unknown>)[key] === value);
    }
    return json(route, 200, page(items, url));
  }
  const audit = /^\/v3\.0\/api\/audit\/([^/]+)$/.exec(path);
  if (audit && method === 'DELETE') {
    state.audit = state.audit.filter((r) => r.id !== audit[1]);
    return noContent(route);
  }
  if (audit) return json(route, 200, state.audit.find((r) => r.id === audit[1]) ?? null);
  return undefined;
}
