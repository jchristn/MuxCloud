import { ApiError, relayPath, type ApiClient } from '@dashboard/api';
import type {
  MuxAnswer,
  MuxApprovalDecision,
  MuxChatCapabilities,
  MuxCheckpointResult,
  MuxCheckpointStatus,
  MuxCompaction,
  MuxEndpoint,
  MuxFileCompletion,
  MuxInstructions,
  MuxKeybindingCommand,
  MuxMcpValidation,
  MuxMemoryList,
  MuxModelList,
  MuxModelLoad,
  MuxModelPricing,
  MuxOverview,
  MuxPage,
  MuxPalette,
  MuxPaletteActive,
  MuxPricingModel,
  MuxProcess,
  MuxProcessOutput,
  MuxPromptCatalogEntry,
  MuxRunCancelReply,
  MuxRunPromptReply,
  MuxRunState,
  MuxRunSummary,
  MuxSearchProvider,
  MuxSearchSettings,
  MuxSessionDetail,
  MuxSessionExport,
  MuxSessionMetadataPatch,
  MuxSessionSaveRequest,
  MuxSessionSummary,
  MuxSkill,
  MuxSkillPack,
  MuxTrust,
  MuxTrustLevel,
  MuxUsageBucket,
  MuxUsageEventsPage,
  MuxUsageFilters,
  MuxUsageQuery,
  MuxUsageRange,
  MuxUsageSeries,
  MuxUsageSummary,
  MuxWorkspace,
  MuxWorktree,
} from '@/types/mux';

/** Generic JSON response for routes whose exact shape is rendered generically. */
export type MuxJson = Record<string, unknown>;

/** The largest page mux serves; lists are read whole, a page at a time. */
export const MUX_PAGE_SIZE = 1000;

const enc = encodeURIComponent;

/** Query string for the usage routes: a window (`from`/`to` win over `range`) plus filters. */
export function usageQuery(q: MuxUsageQuery & { [key: string]: unknown }): string {
  const parts: string[] = [];
  for (const [key, value] of Object.entries(q)) {
    if (value === undefined || value === null || value === '') continue;
    if (key === 'range' && (q.from !== undefined || q.to !== undefined)) continue;
    parts.push(enc(key) + '=' + enc(String(value)));
  }
  return parts.length ? '?' + parts.join('&') : '';
}

/** `path` with `name=value` appended to its query string. */
export function withQuery(path: string, name: string, value: string | number): string {
  return path + (path.includes('?') ? '&' : '?') + enc(name) + '=' + enc(String(value));
}

const wd = (dir?: string | null) => (dir ? 'workingDirectory=' + enc(dir) : '');
const qs = (...parts: string[]) => {
  const kept = parts.filter(Boolean);
  return kept.length ? '?' + kept.join('&') : '';
};

/**
 * Every item of a paged mux collection: reads `pageSize=1000` pages until `totalPages` is reached. Mux answers every
 * collection with `{ items, pageNumber, pageSize, totalCount, totalPages }` and a default page of 25.
 */
export async function readAllPages<T>(getPage: (path: string) => Promise<MuxPage<T>>, path: string): Promise<T[]> {
  const items: T[] = [];
  for (let page = 1; ; page++) {
    const reply = await getPage(withQuery(withQuery(path, 'pageNumber', page), 'pageSize', MUX_PAGE_SIZE));
    items.push(...(reply?.items ?? []));
    if (!reply || !(reply.totalPages > page)) return items;
  }
}

/** The reply of a route that answers `502 UpstreamError` when the endpoint's backend fails, or that 502's error. */
async function upstream<T>(call: Promise<T>): Promise<T | ApiError> {
  try {
    return await call;
  } catch (e) {
    if (e instanceof ApiError && e.status === 502) return e;
    throw e;
  }
}

/**
 * Typed calls to a machine's own mux 3.0 API through the relay (`/m/{machineId}/v3.0/api/...`). Under the parity rule
 * every route the local mux dashboard uses is available here, with the same request and response bodies (camelCase).
 * Configuration collections change one record at a time (`POST`, `PUT`/`PATCH /{id}`, `DELETE /{id}`).
 */
export function muxApi(client: ApiClient, machineId: string) {
  const p = (path: string) => relayPath(machineId, path);
  const get = <T>(path: string) => client.get<T>(p(path));
  const put = <T>(path: string, body: unknown) => client.put<T>(p(path), body);
  const post = <T>(path: string, body: unknown) => client.post<T>(p(path), body);
  const patch = <T>(path: string, body: unknown) => client.request<T>(p(path), { method: 'PATCH', body });
  const del = <T>(path: string) => client.delete<T>(p(path));
  const list = <T>(path: string) => readAllPages<T>((page) => get<MuxPage<T>>(page), path);
  const record = (path: string, id: string) => path + '/' + enc(id);

  return {
    machineId,
    path: p,
    health: () => get<MuxJson>('/v3.0/api/health'),
    overview: () => get<MuxOverview>('/v3.0/api/overview'),

    sessions: () => list<MuxSessionSummary>('/v3.0/api/sessions'),
    session: (id: string) => get<MuxSessionDetail>('/v3.0/api/sessions/detail?id=' + enc(id)),
    saveSession: (request: MuxSessionSaveRequest) => put<MuxSessionSummary>('/v3.0/api/sessions', request),
    patchMetadata: (id: string, metadata: MuxSessionMetadataPatch) => post<MuxSessionSummary>('/v3.0/api/sessions/' + enc(id) + '/metadata', metadata),
    exportSession: (id: string, format: 'md' | 'html' | string) => get<MuxSessionExport>('/v3.0/api/sessions/export?id=' + enc(id) + '&format=' + enc(format)),
    deleteSession: (id: string) => del<null>('/v3.0/api/sessions?id=' + enc(id)),
    compact: (sessionId: string, endpoint?: string) => post<MuxCompaction>('/v3.0/api/sessions/' + enc(sessionId) + '/compact', endpoint ? { endpoint } : {}),

    /** Answer a tool approval; `403` when relayed approvals are off on the machine, `404` when nothing is pending. */
    approve: (runId: string, toolCallId: string, decision: MuxApprovalDecision) =>
      post<MuxRunPromptReply>('/v3.0/api/runs/' + enc(runId) + '/approvals/' + enc(toolCallId), { decision }),
    /** Answer an ask_user question; `404` when it was already answered or timed out. */
    answerQuestion: (answer: MuxAnswer) =>
      post<MuxRunPromptReply>('/v3.0/api/runs/' + enc(answer.runId) + '/questions/' + enc(answer.questionId) + '/answer', {
        answers: answer.answers,
        other: answer.other ?? null,
        skip: answer.skip,
      }),
    runs: () => list<MuxRunSummary>('/v3.0/api/runs'),
    run: (runId: string) => get<MuxRunState>('/v3.0/api/runs/' + enc(runId)),
    cancelRun: (runId: string) => post<MuxRunCancelReply>('/v3.0/api/runs/' + enc(runId) + '/cancel', {}),
    chatCapabilities: () => get<MuxChatCapabilities>('/v3.0/api/chat/capabilities'),

    processes: () => list<MuxProcess>('/v3.0/api/processes'),
    processOutput: (id: string, chars = 20000) => get<MuxProcessOutput>('/v3.0/api/processes/' + enc(id) + '/output?chars=' + chars),
    stopProcess: (id: string) => post<MuxJson>('/v3.0/api/processes/' + enc(id) + '/stop', {}),
    stopAllProcesses: () => post<{ stopped: number }>('/v3.0/api/processes/all/stop', {}),
    clearProcesses: () => del<{ removed: number }>('/v3.0/api/processes'),

    trust: (workingDirectory?: string | null) => get<MuxTrust>('/v3.0/api/trust' + qs(wd(workingDirectory))),
    setTrust: (workingDirectory: string, level: MuxTrustLevel | 'reset') => put<MuxTrust>('/v3.0/api/trust', { workingDirectory, level }),

    searchSettings: () => get<MuxSearchSettings>('/v3.0/api/search/settings'),
    saveSearchSettings: (settings: { enabled: boolean; allowFallback: boolean }) => put<MuxSearchSettings>('/v3.0/api/search/settings', settings),
    createSearchProvider: (provider: MuxSearchProvider) => post<MuxSearchProvider>('/v3.0/api/search/providers', provider),
    replaceSearchProvider: (id: string, provider: MuxSearchProvider) => put<MuxSearchProvider>(record('/v3.0/api/search/providers', id), provider),
    deleteSearchProvider: (id: string) => del<MuxSearchProvider>(record('/v3.0/api/search/providers', id)),
    setDefaultSearchProvider: (id: string) => post<MuxSearchProvider>(record('/v3.0/api/search/providers', id) + '/default', {}),

    keybindingCommands: () => list<MuxKeybindingCommand>('/v3.0/api/keybindings/commands'),
    keybindingOverrides: () => list<{ commandId: string; chord?: string | null }>('/v3.0/api/keybindings'),
    /** Bind one command; a blank chord unbinds it. */
    setKeybinding: (commandId: string, chord: string) => put<MuxJson>(record('/v3.0/api/keybindings', commandId), { chord }),
    /** Reset one command to its default; `404` when it has no override. */
    resetKeybinding: (commandId: string) => del<MuxJson>(record('/v3.0/api/keybindings', commandId)),

    instructions: (workingDirectory?: string | null) => get<MuxInstructions>('/v3.0/api/context/instructions' + qs(wd(workingDirectory))),
    completeFiles: (prefix: string, workingDirectory?: string | null, max = 20) =>
      get<MuxFileCompletion>('/v3.0/api/files/complete' + qs('prefix=' + enc(prefix), wd(workingDirectory), 'max=' + max)),

    endpoints: () => list<MuxEndpoint>('/v3.0/api/endpoints'),
    createEndpoint: (endpoint: Partial<MuxEndpoint>) => post<MuxEndpoint>('/v3.0/api/endpoints', endpoint),
    /** Change the fields sent; a blank secret keeps the stored one. */
    patchEndpoint: (id: string, fields: Partial<MuxEndpoint>) => patch<MuxEndpoint>(record('/v3.0/api/endpoints', id), fields),
    deleteEndpoint: (id: string) => del<MuxEndpoint>(record('/v3.0/api/endpoints', id)),
    setDefaultEndpoint: (id: string) => post<MuxEndpoint>(record('/v3.0/api/endpoints', id) + '/default', {}),
    /** Copy an endpoint, stored secrets included, under a new id and name. */
    duplicateEndpoint: (id: string, name: string) => post<MuxEndpoint>(record('/v3.0/api/endpoints', id) + '/duplicate', { name }),
    /** Warm the endpoint's model; an unreachable backend (`502`) reads as not reachable. */
    loadModel: async (id: string): Promise<MuxModelLoad> => {
      const r = await upstream(post<MuxModelLoad>(record('/v3.0/api/endpoints', id) + '/load', {}));
      return r instanceof ApiError ? { ok: false, reachable: false, error: r.message } : r;
    },
    /** The models the endpoint's credentials can use; a backend failure (`502`) reads as `success: false`. */
    endpointModels: async (id: string): Promise<MuxModelList> => {
      const r = await upstream(get<MuxModelList>(record('/v3.0/api/endpoints', id) + '/models'));
      return r instanceof ApiError
        ? { name: id, adapterType: '', configuredModel: '', success: false, models: [], errorCode: r.detailCode, errorMessage: r.message }
        : r;
    },
    /** One endpoint per model, each a server-side copy of `source` (stored keys carry over). */
    importModels: (source: string, models: string[]) => post<MuxPage<MuxEndpoint>>('/v3.0/api/endpoints/import', { source, models }),

    workspaces: () => list<MuxWorkspace>('/v3.0/api/workspaces'),

    settings: () => get<MuxJson>('/v3.0/api/settings'),
    saveSettings: (settings: MuxJson) => put<MuxJson>('/v3.0/api/settings', settings),

    /** A configuration collection (`/v3.0/api/mcp-servers`, `prompts`, `subagents`, `hooks`, `commands`), whole. */
    records: (path: string) => list<MuxJson>(path),
    createRecord: (path: string, item: MuxJson) => post<MuxJson>(path, item),
    replaceRecord: (path: string, id: string, item: MuxJson) => put<MuxJson>(record(path, id), item),
    deleteRecord: (path: string, id: string) => del<MuxJson>(record(path, id)),
    activatePrompt: (id: string) => post<MuxJson>(record('/v3.0/api/prompts', id) + '/activate', {}),
    validateMcp: (id: string) => post<MuxMcpValidation>(record('/v3.0/api/mcp-servers', id) + '/validate', {}),

    promptCatalog: () => list<MuxPromptCatalogEntry>('/v3.0/api/prompts/catalog'),
    savePromptOverride: (key: string, content: string) => put<MuxPromptCatalogEntry>('/v3.0/api/prompts/catalog', { key, content }),

    skills: () => list<MuxSkill>('/v3.0/api/skills'),
    skill: (name: string) => get<MuxSkill>('/v3.0/api/skills/detail?id=' + enc(name)),
    setSkillEnabled: (name: string, enabled: boolean) => put<MuxJson>('/v3.0/api/skills/enabled', { id: name, enabled }),
    setSkillCategory: (name: string, category: string | null) => put<MuxSkill>('/v3.0/api/skills/category', { id: name, category }),
    skillCategories: () => get<{ known?: string[] } & MuxJson>('/v3.0/api/skills/categories'),
    saveSkillBody: (name: string, body: string) => put<MuxJson>('/v3.0/api/skills/body', { id: name, body }),
    createSkill: (name: string, body: string) => post<MuxJson>('/v3.0/api/skills', { name, body }),
    deleteSkill: (name: string) => del<MuxJson>('/v3.0/api/skills?id=' + enc(name)),
    expandSkill: (input: string) => post<MuxJson>('/v3.0/api/skills/expand', { input }),
    skillPacks: () => list<MuxSkillPack>('/v3.0/api/skills/packs'),
    skillPack: (id: string) => get<MuxSkillPack>('/v3.0/api/skills/packs/' + enc(id)),
    installPack: (pack: string, skill?: string) => post<MuxJson>('/v3.0/api/skills/packs/install', { pack, skill }),
    removePack: (pack: string, skill?: string) => post<MuxJson>('/v3.0/api/skills/packs/remove', { pack, skill }),

    usageFilters: () => get<MuxUsageFilters>('/v3.0/api/usage/filters'),
    usageSummary: (range: MuxUsageRange, filters: MuxUsageQuery = {}) => get<MuxUsageSummary>('/v3.0/api/usage/summary' + usageQuery({ range, ...filters })),
    usageSplit: (range: MuxUsageRange, dimension: string, filters: MuxUsageQuery = {}) =>
      get<MuxPage<MuxUsageSeries>>('/v3.0/api/usage/timeseries/split' + usageQuery({ range, ...filters, dimension })).then((r) => r.items ?? []),
    usageTimeseries: (range: MuxUsageRange, filters: MuxUsageQuery = {}) =>
      get<MuxPage<MuxUsageBucket>>('/v3.0/api/usage/timeseries' + usageQuery({ range, ...filters })).then((r) => r.items ?? []),
    usageBreakdown: (range: MuxUsageRange, dimension: string, filters: MuxUsageQuery = {}) =>
      list<MuxJson>('/v3.0/api/usage/breakdown' + usageQuery({ range, ...filters, dimension })),
    usageHeatmap: (range: MuxUsageRange, tzOffsetMinutes: number, filters: MuxUsageQuery = {}) =>
      get<MuxJson>('/v3.0/api/usage/heatmap' + usageQuery({ range, ...filters, tzOffsetMinutes })),
    usageErrors: (range: MuxUsageRange, filters: MuxUsageQuery = {}) => list<MuxJson>('/v3.0/api/usage/errors' + usageQuery({ range, ...filters })),
    usageEvents: (range: MuxUsageRange, filters: MuxUsageQuery = {}) => get<MuxUsageEventsPage>('/v3.0/api/usage/events' + usageQuery({ range, ...filters })),

    pricing: () => list<MuxModelPricing>('/v3.0/api/pricing/models'),
    setPricing: (modelId: string, prices: MuxPricingModel) => put<MuxModelPricing>(record('/v3.0/api/pricing/models', modelId), prices),
    deletePricing: (modelId: string) => del<MuxModelPricing>(record('/v3.0/api/pricing/models', modelId)),

    palettes: () => list<MuxPalette>('/v3.0/api/palettes'),
    activePalette: () => get<MuxPaletteActive>('/v3.0/api/palettes/active'),
    setActivePalette: (id: string) => put<MuxPaletteActive>('/v3.0/api/palettes/active', { id }),
    createPalette: (palette: MuxPalette) => post<MuxPalette>('/v3.0/api/palettes', palette),
    replacePalette: (palette: MuxPalette) => put<MuxPalette>(record('/v3.0/api/palettes', palette.id), palette),
    deletePalette: (id: string) => del<MuxPalette>(record('/v3.0/api/palettes', id)),

    memory: (workingDirectory?: string | null) => get<MuxMemoryList>('/v3.0/api/memory' + qs(wd(workingDirectory))),
    saveMemory: (entry: { name: string; description: string; content: string; scope: string; workingDirectory?: string | null }) =>
      post<MuxJson>('/v3.0/api/memory', entry),
    deleteMemory: (name: string, scope?: string, workingDirectory?: string | null) =>
      del<MuxJson>('/v3.0/api/memory' + qs('name=' + enc(name), scope ? 'scope=' + enc(scope) : '', wd(workingDirectory))),

    worktrees: (workingDirectory?: string | null) => list<MuxWorktree>('/v3.0/api/worktrees' + qs(wd(workingDirectory))),
    pruneWorktrees: (workingDirectory?: string | null) => post<MuxPage<string>>('/v3.0/api/worktrees/prune' + qs(wd(workingDirectory)), {}),
    deleteWorktree: (name: string, force: boolean, workingDirectory?: string | null) =>
      del<MuxJson>('/v3.0/api/worktrees' + qs('name=' + enc(name), 'force=' + (force ? 'true' : 'false'), wd(workingDirectory))),

    checkpoints: (workingDirectory: string) => get<MuxCheckpointStatus>('/v3.0/api/checkpoints?workingDirectory=' + enc(workingDirectory)),
    undo: (workingDirectory: string) => post<MuxCheckpointResult>('/v3.0/api/checkpoints/undo', { workingDirectory }),
    redo: (workingDirectory: string) => post<MuxCheckpointResult>('/v3.0/api/checkpoints/redo', { workingDirectory }),
  };
}

export type MuxApi = ReturnType<typeof muxApi>;
