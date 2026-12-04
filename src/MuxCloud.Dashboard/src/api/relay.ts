import { ApiError as MuxApiError, collectAll, MuxClient, type FetchLike, type SessionSummary } from '@mux/sdk/rest';
import { ApiError, ClientErrorCodes } from './ApiError';
import type { ApiClient } from './client';

/** Path of a machine-local route through the relay: `/m/{machineId}{path}` (REST_API.md "Relay"). */
export function relayPath(machineId: string, path: string): string {
  return '/m/' + encodeURIComponent(machineId) + (path.startsWith('/') ? path : '/' + path);
}

/** The largest page a mux collection serves. */
export const MUX_PAGE_SIZE = 1000;

function headerRecord(headers: HeadersInit | undefined): Record<string, string> {
  const out: Record<string, string> = {};
  if (!headers) return out;
  if (Array.isArray(headers)) {
    for (const [name, value] of headers) out[name] = value;
  } else if (typeof Headers !== 'undefined' && headers instanceof Headers) {
    headers.forEach((value, name) => {
      out[name] = value;
    });
  } else {
    Object.assign(out, headers);
  }
  return out;
}

/**
 * The `fetch` a {@link MuxClient} uses to reach a machine through the relay: every call goes through the Mux Cloud
 * {@link ApiClient}, so it carries the cloud session (cookie or bearer, refreshed after a 401), `X-Mux-Client`, and
 * `Accept-Language`. The machine's answer comes back unread and unchanged (parity rule); the SDK reads it.
 */
export function relayFetch(client: ApiClient): FetchLike {
  return async (url: string, init: RequestInit) => {
    const path = client.baseUrl && url.startsWith(client.baseUrl) ? url.slice(client.baseUrl.length) : url;
    try {
      return await client.send(path, {
        method: init.method ?? 'GET',
        body: init.body ?? undefined,
        headers: headerRecord(init.headers),
        signal: init.signal ?? undefined,
      });
    } catch (error) {
      // Keep an abort an abort: the SDK rethrows it as is instead of reporting an unreachable server.
      if (error instanceof ApiError && error.code === ClientErrorCodes.Aborted) {
        throw Object.assign(new Error(error.message), { name: 'AbortError' });
      }
      throw error;
    }
  };
}

/**
 * The `@mux/sdk` client for one machine's own mux `/v3.0` API, reached through the relay (`/m/{machineId}`). Every
 * operation the machine serves is a typed method (`machineClient(c, id).sessions.listSessions()`), with the same
 * request and response bodies as at the machine.
 */
export function machineClient(client: ApiClient, machineId: string): MuxClient {
  return new MuxClient({ baseUrl: client.baseUrl + relayPath(machineId, ''), fetch: relayFetch(client) });
}

/**
 * A machine call's failure as a Mux Cloud {@link ApiError}, so one set of helpers (`errorText`, `fieldErrors`) and
 * `instanceof ApiError` checks read both the relay's and the machine's errors. Any other value is returned unchanged.
 */
export function relayError(error: unknown): unknown {
  if (!(error instanceof MuxApiError)) return error;
  return new ApiError(
    error.status,
    error.code,
    error.message,
    error.retryAfterSeconds ?? null,
    error.body ?? null,
    error.requestId ?? null,
  );
}

/** Calls to a machine's own mux API through the relay. Responses are exactly what the machine returned. */
export const relayApi = {
  /** The machine's `@mux/sdk` client (see {@link machineClient}). */
  client: machineClient,
  /** Every conversation on the machine: reads 1000-record pages until `totalPages`. */
  allSessions: async (c: ApiClient, machineId: string, signal?: AbortSignal): Promise<SessionSummary[]> => {
    const mux = machineClient(c, machineId);
    try {
      return await collectAll((pageNumber) =>
        mux.sessions.listSessions({ pageNumber, pageSize: MUX_PAGE_SIZE }, { signal }),
      );
    } catch (error) {
      throw relayError(error);
    }
  },
  /** The URL of the machine's own dashboard, rendered to call back through the relay. */
  dashboardPath: (machineId: string) => relayPath(machineId, '/dashboard'),
};
