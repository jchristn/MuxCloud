import type { Page, WebSocketRoute } from '@playwright/test';
import { settingsResponse } from './settingsFixture';
import {
  ROLE_PERMISSIONS,
  auditRecords,
  credentials,
  entitlements,
  iso,
  machines,
  openapi,
  page,
  personalTenant,
  teamTenant,
  user,
  type Role,
  type machine,
} from './mock/fixtures';
import { json } from './mock/http';
import { tenancyRoute, type TenancyState } from './mock/tenancy';

/** Route mocks that stand in for a Mux Cloud server (REST_API.md, WEBSOCKETS_API.md). Fixtures are in mock/. */
export { machine, machines, now, user } from './mock/fixtures';

export interface MockOptions {
  authenticated?: boolean;
  machineList?: ReturnType<typeof machine>[];
  failSessionsFor?: string;
  emptySessionsFor?: string[];
  /** The caller's role in the session's tenant (default owner). */
  role?: Role;
  /** Whether the caller is a system administrator (default true, as `user.isAdmin`). */
  isAdmin?: boolean;
  /** Start in the team tenant instead of the personal one. */
  team?: boolean;
  /** Make GET /auth/permissions fail, to test the /me fallback. */
  failPermissions?: boolean;
  /** Close every events socket at once, so the dashboard falls back to polling. */
  dropEvents?: boolean;
  /** Make named panels' routes fail with 500: 'stats', 'summary', 'failures'. */
  failPanels?: string[];
  /** Require a CAPTCHA at signup. Only the second token is accepted. */
  captchaSiteKey?: string;
}

export interface MockHandle {
  /** Push an account event to every open events socket. */
  emit: (event: Record<string, unknown>) => void;
  requests: string[];
}

export async function mockServer(pw: Page, options: MockOptions = {}): Promise<MockHandle> {
  let authenticated = options.authenticated ?? true;
  const list = options.machineList ?? machines;
  const sockets: WebSocketRoute[] = [];
  const requests: string[] = [];
  const isAdmin = options.isAdmin ?? true;
  const role: Role = options.role ?? 'owner';
  const failing = new Set(options.failPanels ?? []);
  const state: TenancyState = {
    tenant: { ...(options.team ? teamTenant : personalTenant), role },
    mfaEnabled: false,
    mfaPending: false,
    audit: auditRecords,
    credentials,
  };
  const me = () => ({ ...user, isAdmin, tenantId: state.tenant.tenantId });
  const permissions = () => [...ROLE_PERMISSIONS[role], ...(isAdmin ? ['system.admin'] : [])];
  const signedIn = () => ({ status: 'authenticated', sessionId: 'ses_1', user: me(), tenant: state.tenant });

  await pw.routeWebSocket(/\/v3\.0\/events/, (ws) => {
    if (options.dropEvents) {
      void ws.close({ code: 1011, reason: 'unavailable' });
      return;
    }
    sockets.push(ws);
    ws.send(JSON.stringify({ type: 'server.connected', timestampUtc: iso(0), userId: user.id, heartbeatSeconds: 20 }));
  });

  await pw.route(/\/(v3\.0|m)\//, async (route) => {
    const request = route.request();
    const url = new URL(request.url());
    const path = url.pathname;
    const method = request.method();
    requests.push(method + ' ' + path + url.search);

    if (path.startsWith('/m/')) {
      const [, , id, ...rest] = path.split('/');
      const local = '/' + rest.join('/');
      if (local === '/dashboard')
        return route.fulfill({
          status: 200,
          contentType: 'text/html',
          body:
            '<!doctype html><html><body style="font-family:sans-serif"><h1 id="mux-dashboard">mux dashboard for ' +
            id +
            '</h1></body></html>',
        });
      if (local === '/v3.0/api/sessions') {
        if (options.failSessionsFor === id)
          return json(route, 504, { code: 'Timeout', message: 'The machine did not answer in time.' });
        if (options.emptySessionsFor?.includes(id)) return json(route, 200, page([], url));
        // Mux 3.0: camelCase records in a page.
        return json(
          route,
          200,
          page(
            [
              {
                id: 'ses-' + id.slice(-4) + '-1',
                title: 'Refactor the relay for ' + id.slice(4, 10),
                model: 'claude-opus-5-5',
                endpointName: 'anthropic',
                messageCount: 12,
                workingDirectory: '/Users/ada/Code/Mux',
                updatedUtc: iso(-600_000),
                labels: ['relay'],
              },
              {
                id: 'ses-' + id.slice(-4) + '-2',
                title: 'Write tests',
                model: 'qwen3-coder',
                messageCount: 4,
                workingDirectory: '/home/ada/proj',
                updatedUtc: iso(-86400_000),
              },
            ],
            url,
          ),
        );
      }
      return json(route, 404, { code: 'NotFound' });
    }

    if (path === '/v3.0/api/auth/me')
      return authenticated
        ? json(route, 200, {
            user: me(),
            sessionId: 'ses_1',
            entitlements,
            tenant: state.tenant,
            permissions: permissions(),
          })
        : json(route, 401, { code: 'Unauthorized' });
    if (path === '/v3.0/api/auth/permissions') {
      if (!authenticated) return json(route, 401, { code: 'Unauthorized' });

      if (options.failPermissions) return json(route, 500, { code: 'InternalServerError' });
      return json(route, 200, {
        tenantId: state.tenant.tenantId,
        tenantName: state.tenant.name,
        userId: user.id,
        role,
        permissions: permissions(),
      });
    }
    if (path === '/v3.0/api/auth/login/mfa') {
      const body = request.postDataJSON() as { code: string };
      if (body.code === '000000')
        return json(route, 400, { code: 'InvalidMfaCode', message: 'The code is not right.' });
      authenticated = true;
      return json(route, 200, signedIn());
    }
    if (path === '/v3.0/api/auth/tenant') {
      const body = request.postDataJSON() as { tenantId: string };
      state.tenant = { ...(body.tenantId === teamTenant.tenantId ? teamTenant : personalTenant), role };
      authenticated = true;
      return json(route, 200, signedIn());
    }
    if (path === '/v3.0/api/auth/refresh') return json(route, 401, { code: 'InvalidToken' });
    if (path === '/v3.0/api/auth/login') {
      const body = request.postDataJSON() as { email: string; password: string };
      if (body.password === 'wrong') return json(route, 401, { code: 'InvalidCredentials', message: 'bad' });
      if (body.email === 'new@example.com') return json(route, 403, { code: 'EmailNotVerified' });
      if (body.password === 'locked') return json(route, 429, { code: 'TooManyAttempts' }, { 'Retry-After': '120' });
      if (body.password === 'with-mfa')
        return json(route, 202, {
          code: 'MfaRequired',
          message: 'Enter the code from your authenticator app.',
          mfaToken: 'mft_1',
          expiresUtc: iso(300_000),
        });
      if (body.email === 'teams@example.com')
        return json(route, 200, {
          status: 'tenant_selection_required',
          tenants: [personalTenant, teamTenant],
          tenantSelectionToken: 'tst_1',
          tenantSelectionExpiresUtc: iso(300_000),
        });
      authenticated = true;
      return json(route, 200, signedIn());
    }
    if (path === '/v3.0/api/auth/logout') {
      authenticated = false;
      return route.fulfill({ status: 204 });
    }
    if (path === '/v3.0/api/auth/signup' && method === 'GET')
      return json(route, 200, { captchaSiteKey: options.captchaSiteKey ?? null });
    if (path === '/v3.0/api/auth/signup') {
      const body = request.postDataJSON() as { email: string; captchaToken?: string };
      if (options.captchaSiteKey && body.captchaToken !== 'token-2')
        return json(route, 400, { code: 'BadRequest', field: 'captchaToken', detailCode: 'CaptchaFailed' });
      if (body.email === 'taken@example.com') return json(route, 409, { code: 'EmailInUse' });
      return json(route, 201, { userId: 'usr_new', email: body.email, status: 'pending_verification' });
    }
    if (path === '/v3.0/api/auth/verify') return json(route, 200, { verified: true, email: user.email });
    if (path.startsWith('/v3.0/api/auth/')) return json(route, 202, { accepted: true });

    if (!authenticated) return json(route, 401, { code: 'Unauthorized' });

    const tenancy = tenancyRoute(route, request, url, state);
    if (tenancy) return tenancy;
    if (failing.has('stats') && path === '/v3.0/api/admin/stats')
      return json(route, 500, { code: 'InternalServerError', message: 'boom', requestId: 'req_fail_1' });
    if (failing.has('summary') && path === '/v3.0/api/request-history/summary')
      return json(route, 500, { code: 'InternalServerError', message: 'boom' });
    if (failing.has('failures') && path === '/v3.0/api/request-history')
      return json(route, 500, { code: 'InternalServerError', message: 'boom' });

    if (path === '/v3.0/api/machines/summary') {
      const live = list.filter((m) => !m.revoked);
      const online = live.filter((m) => m.online);
      return json(route, 200, {
        total: live.length,
        online: online.length,
        offline: live.length - online.length,
        revoked: list.length - live.length,
        activeRuns: online.reduce((sum, m) => sum + m.activeRuns, 0),
        awaitingApproval: online.reduce((sum, m) => sum + m.awaitingApproval, 0),
      });
    }
    if (path === '/v3.0/api/machines') {
      let items = list;
      if (url.searchParams.get('includeRevoked') !== 'true') items = items.filter((m) => !m.revoked);
      if (url.searchParams.get('online') === 'true') items = items.filter((m) => m.online);
      if (url.searchParams.get('online') === 'false') items = items.filter((m) => !m.online);
      const name = url.searchParams.get('name');
      if (name) items = items.filter((m) => m.name.includes(name));
      return json(route, 200, page(items, url));
    }
    const machineMatch = /^\/v3\.0\/api\/machines\/([^/]+)(\/.*)?$/.exec(path);
    if (machineMatch) {
      const m = list.find((x) => x.id === decodeURIComponent(machineMatch[1]));
      if (!m) return json(route, 404, { code: 'NotFound' });
      if (machineMatch[2] === '/connections')
        return json(
          route,
          200,
          page([
            {
              id: 'mcn_1',
              machineId: m.id,
              remoteIp: '198.51.100.4',
              muxVersion: '2.0.0',
              connectedUtc: iso(-3600_000),
              closeCode: 4409,
              closeReason: 'replaced',
              bytesIn: 18233,
              bytesOut: 9921,
            },
          ]),
        );
      if (method === 'PUT') return json(route, 200, { ...m, name: (request.postDataJSON() as { name: string }).name });
      if (machineMatch[2] === '/revoke') return json(route, 200, { ...m, revoked: true, online: false });
      if (method === 'DELETE') return route.fulfill({ status: 204 });
      return json(route, 200, m);
    }
    if (path === '/v3.0/api/account') return json(route, 200, user);
    if (path === '/v3.0/api/account/sessions')
      return json(
        route,
        200,
        page([
          {
            id: 'ses_1',
            client: 'web',
            deviceName: 'Chrome on macOS',
            sourceIp: '203.0.113.7',
            userAgent: 'Mozilla/5.0',
            createdUtc: iso(-3600_000),
            lastUsedUtc: iso(-60_000),
            expiresUtc: iso(3600_000),
            current: true,
          },
          {
            id: 'ses_2',
            client: 'mobile',
            deviceName: 'iPhone',
            sourceIp: '203.0.113.9',
            createdUtc: iso(-86400_000),
            lastUsedUtc: iso(-7200_000),
            expiresUtc: iso(86400_000 * 20),
            current: false,
          },
        ]),
      );
    if (path === '/v3.0/api/billing/subscription') return json(route, 200, null);
    if (path === '/v3.0/api/billing/entitlements') return json(route, 200, entitlements);
    if (path === '/v3.0/api/billing/plans')
      return json(
        route,
        200,
        page([
          {
            id: 'pln_1',
            code: 'free',
            name: 'Free',
            priceCents: 0,
            currency: 'usd',
            interval: 'month',
            features: entitlements.features.map((f) => ({ key: f.key, limit: null })),
          },
        ]),
      );
    if (path === '/v3.0/api/admin/stats')
      return json(route, 200, {
        users: 12,
        machines: 30,
        onlineMachines: 18,
        liveConnections: 18,
        relayStreams: 4,
        eventSubscribers: 7,
      });
    if (/^\/v3\.0\/api\/admin\/users\/[^/]+\/password$/.test(path) && method === 'PUT')
      return route.fulfill({ status: 204 });
    if (/^\/v3\.0\/api\/admin\/users\/[^/]+\/password-reset$/.test(path) && method === 'POST')
      return json(route, 202, { accepted: true });
    if (path === '/v3.0/api/admin/users')
      return json(
        route,
        200,
        page([
          me(),
          { ...user, id: 'usr_2', email: 'grace@example.com', isAdmin: false, firstName: 'Grace', lastName: 'Hopper' },
        ]),
      );
    if (path === '/v3.0/api/admin/machines') return json(route, 200, page(list));
    if (path === '/v3.0/api/admin/plans')
      return json(
        route,
        200,
        page([
          {
            id: 'pln_1',
            code: 'free',
            name: 'Free',
            priceCents: 0,
            currency: 'usd',
            interval: 'month',
            active: true,
            public: true,
            features: [{ key: 'machines.max', limit: null }],
          },
        ]),
      );
    if (path === '/v3.0/api/admin/settings') return json(route, 200, settingsResponse());
    if (path === '/v3.0/api/request-history/summary') {
      const from = new Date(url.searchParams.get('fromUtc')!).getTime();
      const minutes = Number(url.searchParams.get('bucketMinutes'));
      const buckets = Array.from({ length: 30 }, (_, i) => ({
        bucketStartUtc: new Date(from + i * 3 * minutes * 60_000).toISOString(),
        bucketEndUtc: new Date(from + (i * 3 + 1) * minutes * 60_000).toISOString(),
        successCount: 5 + (i % 7) * 3,
        failureCount: i % 5 === 0 ? 2 : 0,
        averageDurationMs: 12 + i,
      }));
      return json(route, 200, {
        totalCount: 500,
        totalSuccess: 480,
        totalFailure: 20,
        averageDurationMs: 18.4,
        buckets,
      });
    }
    if (path === '/v3.0/api/request-history')
      return json(
        route,
        200,
        page([
          {
            id: 'req_1',
            method: 'GET',
            path: '/v3.0/api/machines',
            statusCode: 200,
            durationMs: 3.41,
            responseBytes: 812,
            userId: user.id,
            sourceIp: '203.0.113.7',
            isRelay: false,
            createdUtc: iso(-60_000),
          },
          {
            id: 'req_2',
            method: 'POST',
            path: '/m/mch_x/v3.0/api/chat/stream',
            pathTemplate: '/m/{machineId}/...',
            statusCode: 503,
            durationMs: 1.2,
            isRelay: true,
            userId: user.id,
            createdUtc: iso(-120_000),
          },
        ]),
      );
    if (path === '/v3.0/api/request-history/req_1')
      return json(route, 200, {
        id: 'req_1',
        method: 'GET',
        path: '/v3.0/api/machines',
        statusCode: 200,
        durationMs: 3.41,
        createdUtc: iso(-60_000),
        requestHeaders: 'X-Forwarded-For: 203.0.113.9\nAccept: application/json\n',
        responseHeaders: { 'Content-Type': 'application/json' },
        responseBody: '{"items":[]}',
        requestBody: '',
      });
    if (path === '/v3.0/api/health')
      return json(route, 200, { status: 'healthy', product: 'MuxCloud', version: '2.0.0', utc: iso(0) });
    return json(route, 404, { code: 'NotFound' });
  });

  await pw.route('**/openapi.json', (route) => json(route, 200, openapi));

  return {
    requests,
    emit: (event) => {
      for (const ws of sockets) ws.send(JSON.stringify({ timestampUtc: iso(0), ...event }));
    },
  };
}
