import { describe, expect, it, vi } from 'vitest';
import { ApiError as MuxApiError } from '@mux/sdk/rest';
import { ApiClient } from './client';
import { ApiError } from './ApiError';
import { machineClient, relayError } from './relay';
import { errorText } from '../lib/errors';

function json(status: number, body: unknown): Response {
  return new Response(JSON.stringify(body), { status, headers: { 'Content-Type': 'application/json' } });
}

describe('machine calls through @mux/sdk', () => {
  it('reach /m/{machineId} with the cloud session, X-Mux-Client, and the locale', async () => {
    const fetchImpl = vi.fn(async () => json(200, { name: 'mac', version: '3.0.0' }));
    const client = new ApiClient({
      baseUrl: 'https://cloud.example',
      authMode: 'bearer',
      getAccessToken: () => 'tok',
      client: 'web/3.0.0',
      getLocale: () => 'fr',
      fetchImpl: fetchImpl as unknown as typeof fetch,
    });
    await machineClient(client, 'mch 1').endpoints.patchEndpoint('ep_1', { model: 'm' });
    const [url, init] = fetchImpl.mock.calls[0] as unknown as [string, RequestInit];
    expect(url).toBe('https://cloud.example/m/mch%201/v3.0/api/endpoints/ep_1');
    expect(init.method).toBe('PATCH');
    expect(init.body).toBe('{"model":"m"}');
    const headers = init.headers as Record<string, string>;
    expect(headers.Authorization).toBe('Bearer tok');
    expect(headers['X-Mux-Client']).toBe('web/3.0.0');
    expect(headers['Accept-Language']).toBe('fr');
    expect(headers['Content-Type']).toBe('application/json');
  });

  it('refreshes the cloud session after a 401 and retries once', async () => {
    let calls = 0;
    const fetchImpl = vi.fn(async () =>
      ++calls === 1 ? json(401, { code: 'Unauthorized' }) : json(200, { ok: true }),
    );
    const refreshTokens = vi.fn(async () => true);
    const client = new ApiClient({
      authMode: 'bearer',
      getAccessToken: () => 't',
      refreshTokens,
      fetchImpl: fetchImpl as unknown as typeof fetch,
    });
    await machineClient(client, 'mch_1').health.getHealth();
    expect(refreshTokens).toHaveBeenCalledTimes(1);
    expect(fetchImpl).toHaveBeenCalledTimes(2);
  });

  it("reads the machine's error unchanged and converts it for the shared helpers", async () => {
    const fetchImpl = vi.fn(async () =>
      json(409, {
        code: 'Conflict',
        message: 'Name taken.',
        field: 'name',
        detailCode: 'Duplicate',
        requestId: 'req_1',
      }),
    );
    const client = new ApiClient({ fetchImpl: fetchImpl as unknown as typeof fetch });
    const failure = await machineClient(client, 'mch_1')
      .endpoints.createEndpoint({ name: 'x' })
      .catch((e: unknown) => e);
    expect(failure).toBeInstanceOf(MuxApiError);
    const converted = relayError(failure);
    expect(converted).toBeInstanceOf(ApiError);
    expect(converted).toMatchObject({
      status: 409,
      code: 'Conflict',
      requestId: 'req_1',
      field: 'name',
      detailCode: 'Duplicate',
    });
    expect(errorText(failure)).toMatchObject({ key: 'errors.Conflict', detail: 'Name taken.', requestId: 'req_1' });
    expect(relayError('plain')).toBe('plain');
  });

  it('keeps an abort an abort', async () => {
    const controller = new AbortController();
    const fetchImpl = vi.fn(async () => {
      throw Object.assign(new Error('aborted'), { name: 'AbortError' });
    });
    const client = new ApiClient({ fetchImpl: fetchImpl as unknown as typeof fetch });
    controller.abort();
    const failure = await machineClient(client, 'mch_1')
      .health.getHealth({ signal: controller.signal })
      .catch((e: unknown) => e);
    expect((failure as Error).name).toBe('AbortError');
  });
});
