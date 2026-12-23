/** One candidate from `GET /mcp/import/candidates` (mux 3.1), with only the fields the screen reads. */
export interface ImportCandidate {
  id: string;
  name: string;
  sourceName: string;
  sourceKey: string;
  scope: string;
  status: string;
  reasonCode?: string | null;
  reason?: string | null;
  importable: boolean;
  secrets: { field: string; key: string }[];
}

/** One source report (a config file mux knows of), with the remembered decision. */
export interface ImportSource {
  sourceKey: string;
  sourceName: string;
  scope: string;
  exists: boolean;
  decision?: string | null;
}

const REASON_KEYS: Record<string, string> = {
  'duplicate-name': 'duplicateName',
  'duplicate-definition': 'duplicateDefinition',
  'duplicate-in-scan': 'duplicateInScan',
  'sse-unsupported': 'sseUnsupported',
  'unknown-transport': 'unknownTransport',
  disabled: 'disabled',
  incomplete: 'incomplete',
  'bad-url': 'badUrl',
};

/** The i18n key for a skip reason, or null for an unknown code (show the machine's own `reason` text). */
export function reasonKey(code: string | null | undefined): string | null {
  const k = code ? REASON_KEYS[code] : undefined;
  return k ? 'mobile.mcpImport.reason.' + k : null;
}

/**
 * The candidates checked when the screen opens: the user's own new servers, except from a source the user declined
 * before. Project files and skipped servers start unchecked.
 */
export function defaultSelection(candidates: ImportCandidate[], sources: ImportSource[]): string[] {
  const declined = new Set(sources.filter((s) => s.decision === 'declined').map((s) => s.sourceKey));
  return candidates.filter((c) => c.importable && c.scope !== 'project' && !declined.has(c.sourceKey)).map((c) => c.id);
}

/** Candidates grouped by source, in first-seen order. */
export function groupBySource(candidates: ImportCandidate[]): { sourceKey: string; sourceName: string; items: ImportCandidate[] }[] {
  const groups: { sourceKey: string; sourceName: string; items: ImportCandidate[] }[] = [];
  for (const c of candidates) {
    let g = groups.find((x) => x.sourceKey === c.sourceKey);
    if (!g) {
      g = { sourceKey: c.sourceKey, sourceName: c.sourceName, items: [] };
      groups.push(g);
    }
    g.items.push(c);
  }
  return groups;
}

/**
 * The `POST /mcp/import` body: the checked importable candidates, secrets only for checked candidates that still exist,
 * and the sources to remember as declined.
 */
export function importRequest(candidates: ImportCandidate[], selected: string[], secrets: string[], decline: string[]) {
  const importable = new Set(candidates.filter((c) => c.importable).map((c) => c.id));
  const chosen = selected.filter((id) => importable.has(id));
  return {
    candidates: chosen,
    includeSecrets: secrets.filter((id) => chosen.includes(id)),
    decline: [...new Set(decline)],
    remember: true,
  };
}
