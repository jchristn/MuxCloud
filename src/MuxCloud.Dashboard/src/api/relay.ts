import type { ApiClient } from './client';
import type { MuxPage, MuxSessionSummary } from '../types';

/** Path of a machine-local route through the relay: `/m/{machineId}{path}` (REST_API.md "Relay"). */
export function relayPath(machineId: string, path: string): string {
  return '/m/' + encodeURIComponent(machineId) + (path.startsWith('/') ? path : '/' + path);
}

/** The largest page a mux collection serves. */
export const MUX_PAGE_SIZE = 1000;

/** Calls to a machine's own mux API through the relay. Responses are exactly what the machine returned. */
export const relayApi = {
  /** One page of the machine's conversations (mux GET /v3.0/api/sessions; page size 1 to 1000). */
  sessions: (c: ApiClient, machineId: string, pageNumber = 1, pageSize = MUX_PAGE_SIZE, signal?: AbortSignal) =>
    c.get<MuxPage<MuxSessionSummary>>(
      relayPath(machineId, '/v3.0/api/sessions?pageNumber=' + pageNumber + '&pageSize=' + pageSize),
      { signal },
    ),
  /** Every conversation on the machine: reads pages until `totalPages`. */
  allSessions: async (c: ApiClient, machineId: string, signal?: AbortSignal) => {
    const items: MuxSessionSummary[] = [];
    for (let pageNumber = 1; ; pageNumber++) {
      const page = await relayApi.sessions(c, machineId, pageNumber, MUX_PAGE_SIZE, signal);
      items.push(...(page?.items ?? []));
      if (!page || pageNumber >= page.totalPages || !page.items?.length) return items;
    }
  },
  /** Generic JSON call to a machine route. */
  call: <T>(c: ApiClient, machineId: string, method: string, path: string, body?: unknown) =>
    c.request<T>(relayPath(machineId, path), { method, body }),
  /** The URL of the machine's own dashboard, rendered to call back through the relay. */
  dashboardPath: (machineId: string) => relayPath(machineId, '/dashboard'),
};
