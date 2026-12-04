import type { ApiClient } from './client';
import type { AuditQuery, AuditRecord, DeletedCountResponse, Page } from '../types';

const base = '/v3.0/api/audit';

/** Tenant-scoped audit records (REST_API.md "Audit"): `audit.read` to list, `audit.delete` to delete. */
export const auditApi = {
  list: (c: ApiClient, query?: AuditQuery) => c.get<Page<AuditRecord>>(base, { query }),
  get: (c: ApiClient, id: string) => c.get<AuditRecord>(base + '/' + encodeURIComponent(id)),
  remove: (c: ApiClient, id: string) => c.delete<null>(base + '/' + encodeURIComponent(id)),
  /** Delete by filter; at least one filter is required. */
  removeMatching: (c: ApiClient, query: Omit<AuditQuery, 'pageNumber' | 'pageSize' | 'sortBy' | 'sortDir'>) =>
    c.delete<DeletedCountResponse>(base, undefined, { query }),
};
