import { describe, expect, it, vi } from 'vitest';
import { ApiClient } from './client';
import { ApiError } from './ApiError';
import { auditApi } from './audit';
import { authApi } from './auth';
import { credentialsApi, mfaApi } from './security';
import { tenancyApi } from './tenancy';
import { errorText, fieldErrors } from '../lib/errors';
import { loginOutcome } from '../lib/loginOutcome';
import { can, canManageMachine } from '../lib/permissions';
import { toListQuery } from '../lib/listQuery';
import { labelKey } from '../lib/labels';

function json(status: number, body: unknown): Response {
  return new Response(body === undefined ? null : JSON.stringify(body), {
    status,
    headers: { 'Content-Type': 'application/json' },
  });
}

function capture(body: unknown, status = 200) {
  const fetchImpl = vi.fn(async () => json(status, body));
  return {
    client: new ApiClient({ fetchImpl }),
    calls: () => fetchImpl.mock.calls as unknown as [string, RequestInit][],
  };
}

describe('3.0.0 API modules', () => {
  it('sign in answers classify into MFA, tenant selection, or signed in', async () => {
    const { client } = capture({ code: 'MfaRequired', message: 'm', mfaToken: 'mft_1', expiresUtc: 'x' }, 202);
    const mfa = loginOutcome(await authApi.signIn(client, { email: 'a@b.c', password: 'p' }));
    expect(mfa).toEqual({ kind: 'mfa', mfaToken: 'mft_1', expiresUtc: 'x' });
    const tenants = [{ tenantId: 'ten_1', name: 'A', role: 'owner', isPersonal: true, joinedUtc: 'x' }];
    expect(
      loginOutcome({
        status: 'tenant_selection_required',
        tenants,
        tenantSelectionToken: 'tst_1',
      } as never),
    ).toMatchObject({ kind: 'tenant', tenants, selectionToken: 'tst_1' });
    expect(loginOutcome({ status: 'authenticated', user: {} } as never).kind).toBe('authenticated');
  });

  it('tenant, credential, MFA, and audit routes', async () => {
    const page = { items: [], pageNumber: 1, pageSize: 25, totalCount: 0, totalPages: 0 };
    const { client, calls } = capture(page);
    await tenancyApi.members(client, 'ten_1', { sortBy: 'email', sortDir: 'asc' });
    await tenancyApi.invite(client, 'ten_1', { email: 'g@x.io', role: 'viewer' });
    await tenancyApi.setRole(client, 'ten_1', 'usr_2', 'admin');
    await tenancyApi.accept(client, 'inv_1');
    await credentialsApi.create(client, { name: 'ci', expiresUtc: null });
    await mfaApi.disable(client, 'pw', '123456');
    await mfaApi.adminReset(client, 'usr_9');
    await auditApi.removeMatching(client, { eventType: 'auth.login' });
    const seen = calls().map(([url, init]) => (init.method ?? 'GET') + ' ' + url);
    expect(seen).toEqual([
      'GET /v3.0/api/tenants/ten_1/members?sortBy=email&sortDir=asc',
      'POST /v3.0/api/tenants/ten_1/invitations',
      'PUT /v3.0/api/tenants/ten_1/members/usr_2',
      'POST /v3.0/api/invitations/inv_1/accept',
      'POST /v3.0/api/account/credentials',
      'POST /v3.0/api/account/mfa/disable',
      'DELETE /v3.0/api/admin/users/usr_9/mfa',
      'DELETE /v3.0/api/audit?eventType=auth.login',
    ]);
    expect(JSON.parse(calls()[5][1].body as string)).toEqual({ password: 'pw', code: '123456' });
  });

  it('raw streams the body through onChunk', async () => {
    const encoder = new TextEncoder();
    const stream = new ReadableStream<Uint8Array>({
      start(controller) {
        controller.enqueue(encoder.encode('data: one\n\n'));
        controller.enqueue(encoder.encode('data: two\n\n'));
        controller.close();
      },
    });
    const client = new ApiClient({ fetchImpl: async () => new Response(stream, { status: 200 }) });
    const seen: string[] = [];
    const result = await client.raw('GET', '/v3.0/events', null, {}, undefined, (text) => seen.push(text));
    expect(seen).toEqual(['data: one\n\n', 'data: one\n\ndata: two\n\n']);
    expect(result.bodyText).toBe('data: one\n\ndata: two\n\n');
    expect(result.bytes).toBe(22);
  });
});

describe('3.0.0 shared helpers', () => {
  it('errors localize code, detailCode, and per-field errors', () => {
    const error = new ApiError(400, 'ValidationFailed', 'bad', null, {
      code: 'ValidationFailed',
      message: 'bad',
      field: 'name',
      detailCode: 'TooLong',
      args: { max: '100' },
      errors: [{ field: 'email', code: 'InvalidEmail', message: 'email is not valid.' }],
      requestId: 'req_1',
    });
    const text = errorText(error);
    expect(text.key).toBe('errors.ValidationFailed');
    expect(text.detailKey).toBe('errors.detail.TooLong');
    expect(text.values.max).toBe('100');
    const fields = fieldErrors(error);
    expect(fields.email.key).toBe('errors.detail.InvalidEmail');
    expect(fields.name).toMatchObject({ key: 'errors.detail.TooLong', values: { field: 'name', max: '100' } });
    expect(fieldErrors(new ApiError(409, 'Conflict', 'x'))).toEqual({});
    const mfa = new ApiError(400, 'InvalidMfaCode', 'wrong', null, { code: 'InvalidMfaCode', field: 'code' });
    expect(fieldErrors(mfa).code.key).toBe('errors.InvalidMfaCode');
    expect(errorText(new ApiError(412, 'PreconditionFailed', 'stale')).key).toBe('errors.PreconditionFailed');
  });

  it('permissions decide what to show', () => {
    const member = ['machines.read', 'machines.manage.own', 'machines.relay.own'];
    expect(can(member, 'machines.read')).toBe(true);
    expect(can(member, 'members.manage')).toBe(false);
    expect(canManageMachine(member, { userId: 'usr_1' }, 'usr_1')).toBe(true);
    expect(canManageMachine(member, { userId: 'usr_2' }, 'usr_1')).toBe(false);
    expect(canManageMachine(['machines.manage'], { userId: 'usr_2' }, 'usr_1')).toBe(true);
  });

  it('list queries carry paging, sort, and non-empty filters', () => {
    expect(
      toListQuery({
        pageNumber: 2,
        pageSize: 50,
        sortBy: 'name',
        sortDir: 'desc',
        filters: { name: 'mac', online: '', toUtc: '2026-11-17T12:00:00Z' },
      }),
    ).toEqual({
      pageNumber: 2,
      pageSize: 50,
      sortBy: 'name',
      sortDir: 'desc',
      name: 'mac',
      toUtc: '2026-11-17T12:00:00Z',
    });
    expect(toListQuery({ pageNumber: 1, pageSize: 25 })).toEqual({ pageNumber: 1, pageSize: 25 });
  });

  it('labels map wire values to catalog keys', () => {
    expect(labelKey('auditEvent', 'auth.login.mfa')).toBe('labels.auditEvent.auth_login_mfa');
    expect(labelKey('role', 'Owner')).toBe('labels.role.owner');
    expect(labelKey('role', 'emperor')).toBeNull();
  });
});
