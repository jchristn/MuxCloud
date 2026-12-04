import { MuxClient, collectAll, type Page } from '@mux/sdk/rest';
import { relayFetch, relayPath, type ApiClient } from '@dashboard/api';

/** The largest page mux serves; lists the app shows whole are read a page at a time. */
export const MUX_PAGE_SIZE = 1000;

/**
 * A machine's own mux `/v3.0` API through the relay (`/m/{machineId}`): the `@mux/sdk` client, so every operation the
 * machine serves is a typed method with the machine's own request and response bodies (parity rule). Calls go through
 * the app's Mux Cloud client (bearer token, refresh after a 401, `X-Mux-Client`, `Accept-Language`). A machine's error
 * is the SDK's `ApiError`; `relayError` (or the shared `errorText`) reads it like a cloud error.
 */
export class MachineApi extends MuxClient {
  /** The machine this client reaches. */
  readonly machineId: string;

  constructor(client: ApiClient, machineId: string) {
    super({ baseUrl: client.baseUrl + relayPath(machineId, ''), fetch: relayFetch(client) });
    this.machineId = machineId;
  }
}

/** The paging part of every list query. */
export interface PageQuery {
  pageNumber: number;
  pageSize: number;
}

/**
 * Every record of a mux collection: reads 1000-record pages until `totalPages`. `list` receives the page query to
 * spread into the operation's own query (`(q) => api.sessions.listSessions(q)`).
 */
export function listAll<T>(list: (query: PageQuery) => Promise<Page<T>>): Promise<T[]> {
  return collectAll((pageNumber) => list({ pageNumber, pageSize: MUX_PAGE_SIZE }));
}
