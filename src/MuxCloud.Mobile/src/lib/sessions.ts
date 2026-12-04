import type { Machine } from '@dashboard/types';
import type { MuxSessionSummary } from '@/types/mux';

/** A conversation row in the cross-machine list. */
export interface ConversationRow {
  key: string;
  machineId: string;
  machineName: string;
  session: MuxSessionSummary;
}

/** Outcome of loading one machine's sessions (`GET /m/{id}/v3.0/api/sessions`, every page). */
export interface MachineLoadResult {
  machine: Machine;
  sessions: MuxSessionSummary[] | null;
  errorCode: string | null;
}

/** Merge per-machine results into rows sorted by last update, newest first. */
export function mergeConversations(results: MachineLoadResult[]): ConversationRow[] {
  const rows: ConversationRow[] = [];
  for (const result of results) {
    for (const session of result.sessions ?? []) {
      rows.push({ key: result.machine.id + '/' + session.id, machineId: result.machine.id, machineName: result.machine.name, session });
    }
  }
  const stamp = (r: ConversationRow) => r.session.updatedUtc ?? r.session.createdUtc ?? '';
  return rows.sort((a, b) => stamp(b).localeCompare(stamp(a)));
}

/** Filter rows by machine and by a search over title, model, endpoint, folder, labels, and machine name. */
export function filterConversations(rows: ConversationRow[], machineId: string, search: string): ConversationRow[] {
  const term = search.trim().toLowerCase();
  return rows.filter((row) => {
    if (machineId && row.machineId !== machineId) return false;
    if (!term) return true;
    const s = row.session;
    return [s.title, s.model, s.endpointName, s.workingDirectory, ...(s.labels ?? []), row.machineName].join(' ').toLowerCase().includes(term);
  });
}

/** Filter sessions by a search term and by an exact label or tag ("key=value"). Exported for tests. */
export function filterSessions(sessions: MuxSessionSummary[], search: string, facet: string): MuxSessionSummary[] {
  const term = search.trim().toLowerCase();
  return sessions
    .filter((s) => {
      if (facet) {
        const labelHit = (s.labels ?? []).includes(facet);
        const tagHit = (s.tags ?? []).some((tg) => tg.key + '=' + tg.value === facet);
        if (!labelHit && !tagHit) return false;
      }
      if (!term) return true;
      return [s.title, s.model, s.endpointName, s.workingDirectory, ...(s.labels ?? []), ...(s.tags ?? []).map((tg) => tg.key + ' ' + tg.value)]
        .join(' ')
        .toLowerCase()
        .includes(term);
    })
    .sort((a, b) => (b.updatedUtc ?? b.createdUtc ?? '').localeCompare(a.updatedUtc ?? a.createdUtc ?? ''));
}

/** Labels and tags present across sessions, as filter chips. */
export function facetsOf(sessions: MuxSessionSummary[]): string[] {
  const set = new Set<string>();
  for (const s of sessions) {
    for (const l of s.labels ?? []) set.add(l);
    for (const tg of s.tags ?? []) set.add(tg.key + '=' + tg.value);
  }
  return [...set].sort();
}

/** Last path segment of a working folder ("/Users/me/src/acme-api/" becomes "acme-api"), for compact rows. */
export function folderName(path: string | undefined): string {
  const trimmed = (path ?? '').replace(/[\\/]+$/, '');
  const parts = trimmed.split(/[\\/]/);
  return parts[parts.length - 1] || trimmed;
}
