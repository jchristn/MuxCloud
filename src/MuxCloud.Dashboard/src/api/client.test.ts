import { describe, expect, it, vi } from 'vitest';
import { ApiClient } from './client';
import { ApiError } from './ApiError';
import { adminApi } from './admin';
import { authApi } from './auth';
import { billingApi } from './billing';
import { machinesApi } from './machines';
import { MUX_PAGE_SIZE, relayApi } from './relay';

function json(status: number, body: unknown, headers: Record<string, string> = {}): Response {
  return new Response(body === undefined ? null : JSON.stringify(body), {
    status,
    headers: { 'Content-Type': 'application/json', ...headers },
  });
}

describe('ApiClient', () => {
  it('sends cookies in cookie mode and builds query strings', async () => {
    const fetchImpl = vi.fn(async () => json(200, { items: [], pageNumber: 1, pageSize: 25, totalCount: 0 }));
    const client = new ApiClient({ fetchImpl });
    await machinesApi.list(client, { online: true, name: 'mac', pageNumber: 2 });
    const [url, init] = fetchImpl.mock.calls[0] as unknown as [string, RequestInit];
    expect(url).toBe('/v3.0/api/machines?online=true&name=mac&pageNumber=2');
    expect(init.credentials).toBe('include');
    expect((init.headers as Record<string, string>).Authorization).toBeUndefined();
  });

  it('adds the bearer token and Accept-Language in bearer mode', async () => {
    const fetchImpl = vi.fn(async () =>
      json(200, { user: {}, sessionId: 's', entitlements: { accountId: 'a', planCode: 'free', features: [] } }),
    );
    const client = new ApiClient({
      baseUrl: 'https://app.usemux.ai/',
      authMode: 'bearer',
      getAccessToken: () => 'mca_1',
      getLocale: () => 'de',
      fetchImpl,
    });
    await authApi.me(client);
    const [url, init] = fetchImpl.mock.calls[0] as unknown as [string, RequestInit];
    expect(url).toBe('https://app.usemux.ai/v3.0/api/auth/me');
    const headers = init.headers as Record<string, string>;
    expect(headers.Authorization).toBe('Bearer mca_1');
    expect(headers['Accept-Language']).toBe('de');
    expect(init.credentials).toBe('omit');
  });

  it('refreshes once on 401 and retries (cookie mode)', async () => {
    const responses = [json(401, { code: 'Unauthorized' }), json(200, { sessionId: 's2' }), json(200, { id: 'usr_1' })];
    const fetchImpl = vi.fn(async () => responses.shift()!);
    const client = new ApiClient({ fetchImpl });
    const user = await client.get<{ id: string }>('/v3.0/api/account');
    expect(user.id).toBe('usr_1');
    expect((fetchImpl.mock.calls[1] as unknown as [string])[0]).toBe('/v3.0/api/auth/refresh');
  });

  it('shares one refresh between concurrent 401s and reports unauthorized when refresh fails', async () => {
    const onUnauthorized = vi.fn();
    let refreshCalls = 0;
    const fetchImpl = vi.fn(async (url: string) => {
      if (url.endsWith('/auth/refresh')) {
        refreshCalls++;
        return json(401, { code: 'InvalidToken' });
      }
      return json(401, { code: 'Unauthorized' });
    });
    const client = new ApiClient({ fetchImpl: fetchImpl as unknown as typeof fetch, onUnauthorized });
    await Promise.allSettled([client.get('/v3.0/api/a'), client.get('/v3.0/api/b')]);
    expect(refreshCalls).toBe(1);
    expect(onUnauthorized).toHaveBeenCalled();
  });

  it('keeps the session when a signed-in call answers 401 InvalidCredentials (a wrong password)', async () => {
    const onUnauthorized = vi.fn();
    const fetchImpl = vi.fn(async () => json(401, { code: 'InvalidCredentials', message: 'wrong password' }));
    const client = new ApiClient({ fetchImpl: fetchImpl as unknown as typeof fetch, onUnauthorized });
    await expect(client.post('/v3.0/api/account/mfa/enroll', { password: 'x' })).rejects.toMatchObject({
      code: 'InvalidCredentials',
    });
    expect(fetchImpl).toHaveBeenCalledTimes(1);
    expect(onUnauthorized).not.toHaveBeenCalled();
  });

  it('does not refresh for the login route itself', async () => {
    const fetchImpl = vi.fn(async () => json(401, { code: 'InvalidCredentials', message: 'nope' }));
    const client = new ApiClient({ fetchImpl });
    await expect(authApi.login(client, { email: 'a@b.c', password: 'x' })).rejects.toMatchObject({
      code: 'InvalidCredentials',
      status: 401,
    });
    expect(fetchImpl).toHaveBeenCalledTimes(1);
  });

  it('parses error bodies and Retry-After', async () => {
    const fetchImpl = vi.fn(async () =>
      json(429, { code: 'TooManyAttempts', message: 'slow down' }, { 'Retry-After': '60' }),
    );
    const client = new ApiClient({ fetchImpl });
    const error = (await client.post('/v3.0/api/auth/login', {}).catch((e) => e)) as ApiError;
    expect(error).toBeInstanceOf(ApiError);
    expect(error.code).toBe('TooManyAttempts');
    expect(error.retryAfterSeconds).toBe(60);
    expect(error.message).toBe('slow down');
  });

  it('sends X-Mux-Client when configured', async () => {
    const fetchImpl = vi.fn(async (_input: RequestInfo | URL, _init?: RequestInit) => json(200, {}));
    await new ApiClient({ fetchImpl, client: 'web/3.0.0' }).get('/v3.0/api/account');
    const init = fetchImpl.mock.calls[0][1] as RequestInit;
    expect((init.headers as Record<string, string>)['X-Mux-Client']).toBe('web/3.0.0');
  });

  it('reads the request id, field detail, and the 2.x error key', async () => {
    const fetchImpl = vi.fn(async () =>
      json(400, {
        code: 'BadRequest',
        message: 'too short',
        requestId: 'req_1',
        field: 'password',
        detailCode: 'TooShort',
      }),
    );
    const client = new ApiClient({ fetchImpl });
    const error = (await client.post('/v3.0/api/auth/signup', {}).catch((e) => e)) as ApiError;
    expect(error.requestId).toBe('req_1');
    expect(error.field).toBe('password');
    expect(error.detailCode).toBe('TooShort');
    const legacy = new ApiClient({
      fetchImpl: vi.fn(async () =>
        json(426, { error: 'ClientUpgradeRequired', message: 'update' }, { 'X-Request-Id': 'req_2' }),
      ),
    });
    const old = (await legacy.get('/v3.0/api/account').catch((e) => e)) as ApiError;
    expect(old.code).toBe('ClientUpgradeRequired');
    expect(old.requestId).toBe('req_2');
  });

  it('sends list conventions and reads paged plans, overrides, and the machine summary', async () => {
    const fetchImpl = vi.fn(async (_input: RequestInfo | URL, _init?: RequestInit) =>
      json(200, { items: [], pageNumber: 1, pageSize: 1000, totalCount: 0, totalPages: 0 }),
    );
    const client = new ApiClient({ fetchImpl });
    await machinesApi.list(client, { sortBy: 'name', sortDir: 'asc', fromUtc: '2026-01-01T00:00:00Z' });
    await billingApi.plans(client, { pageSize: 1000 });
    await adminApi.overrides(client, 'acc_1', { pageSize: 1000 });
    await machinesApi.summary(client);
    const urls = fetchImpl.mock.calls.map((call) => String(call[0]));
    expect(urls).toEqual([
      '/v3.0/api/machines?sortBy=name&sortDir=asc&fromUtc=2026-01-01T00%3A00%3A00Z',
      '/v3.0/api/billing/plans?pageSize=1000',
      '/v3.0/api/admin/accounts/acc_1/overrides?pageSize=1000',
      '/v3.0/api/machines/summary',
    ]);
  });

  it('turns network failures into NetworkError and 204 into null', async () => {
    const failing = new ApiClient({
      fetchImpl: vi.fn(async () => {
        throw new TypeError('offline');
      }),
    });
    await expect(failing.get('/x')).rejects.toMatchObject({ code: 'NetworkError', status: 0 });
    const ok = new ApiClient({ fetchImpl: vi.fn(async () => new Response(null, { status: 204 })) });
    expect(await ok.delete('/x')).toBeNull();
  });

  it('reads every page of the 3.0 sessions of a machine (camelCase, paged)', async () => {
    const seen: string[] = [];
    const fetchImpl = vi.fn(async (url: string) => {
      seen.push(url);
      const pageNumber = Number(new URL(url, 'http://127.0.0.1').searchParams.get('pageNumber'));
      return json(200, {
        items: [{ id: 'ses_' + pageNumber, title: 'Page ' + pageNumber }],
        pageNumber,
        pageSize: MUX_PAGE_SIZE,
        totalCount: 2,
        totalPages: 2,
      });
    });
    const client = new ApiClient({ fetchImpl: fetchImpl as unknown as typeof fetch });
    const sessions = await relayApi.allSessions(client, 'mch_1');
    expect(sessions.map((s) => s.id)).toEqual(['ses_1', 'ses_2']);
    expect(seen[0]).toContain('/m/mch_1/v3.0/api/sessions?pageNumber=1&pageSize=1000');
    expect(seen).toHaveLength(2);
  });

  it('builds relay paths and WebSocket URLs', () => {
    expect(relayApi.dashboardPath('mch_1')).toBe('/m/mch_1/dashboard');
    const client = new ApiClient({ baseUrl: 'https://app.usemux.ai' });
    expect(client.wsUrl('/v3.0/events', { ticket: 'wst_1' })).toBe('wss://app.usemux.ai/v3.0/events?ticket=wst_1');
    const sameOrigin = new ApiClient();
    expect(sameOrigin.wsUrl('/v3.0/events', undefined, 'http://127.0.0.1:5173')).toBe(
      'ws://127.0.0.1:5173/v3.0/events',
    );
  });
});
