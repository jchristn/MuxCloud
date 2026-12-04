/**
 * Shapes returned by a machine's own mux 3.0 API (relayed through /m/{machineId}). Every body is camelCase JSON.
 * Source: the Mux repository's docs/REST_API.md and src/Mux.Server/Models (Requests and Responses).
 */

export interface MuxSessionTag {
  key: string;
  value: string;
}

export interface MuxSessionSummary {
  id: string;
  title?: string;
  endpointName?: string;
  model?: string;
  createdUtc?: string;
  updatedUtc?: string;
  messageCount?: number;
  workingDirectory?: string;
  labels?: string[];
  tags?: MuxSessionTag[];
}

/** A page of a mux collection: every mux list route answers this way (`?pageNumber=&pageSize=`, size 1 to 1000). */
export interface MuxPage<T> {
  items: T[];
  pageNumber: number;
  pageSize: number;
  totalCount: number;
  totalPages: number;
}
