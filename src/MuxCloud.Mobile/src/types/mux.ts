/**
 * Shapes of a machine's own mux 3.0 API, relayed through `/m/{machineId}`. Every body is camelCase JSON. Sources: the
 * Mux repository's src/Mux.Server/Models (Requests and Responses), docs/REST_API.md, and WEBSOCKETS_API.md (the run
 * event envelopes and the chat stream's Server-Sent Events). Mobile talks only to 3.0 machines: the tunnel protocol 3
 * handshake guarantees it.
 */

/** Mux's `ErrorResponse`: every REST failure, a WebSocket `error` frame, and the chat stream's terminal `error` event. */
export interface MuxErrorResponse {
  /** PascalCase code shared with Mux Cloud: `BadRequest`, `NotFound`, `UpstreamError`, and so on. */
  code: string;
  message: string;
  requestId?: string;
  errors?: { field?: string; code?: string; message?: string }[];
  field?: string;
  detailCode?: string;
  args?: Record<string, string>;
  retryAfterSeconds?: number;
  reason?: string;
  requiredPermission?: string;
}

/** A page of a collection: every mux list route answers this way (`?pageNumber=&pageSize=`, page size 1 to 1000). */
export interface MuxPage<T> {
  items: T[];
  pageNumber: number;
  pageSize: number;
  totalCount: number;
  totalPages: number;
}

/** A configuration record mux changes one at a time: a stable id (`ep_`, `mcp_`, `prm_`, ...) and a revision. */
export interface MuxRecord {
  id?: string | null;
  revision?: string | null;
}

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

export interface MuxToolCall {
  id: string;
  name: string;
  arguments: string;
}

export interface MuxChatStats {
  ttftMs?: number;
  streamingMs?: number;
  totalMs?: number;
  inputTokens?: number;
  outputTokens?: number;
  totalTokens?: number;
}

export interface MuxChatMessage {
  role: 'user' | 'assistant' | 'system' | 'tool' | string;
  content: string;
  reasoning?: string | null;
  displayOnly?: boolean;
  model?: string | null;
  stats?: MuxChatStats | null;
  toolCalls?: MuxToolCall[] | null;
  toolCallId?: string | null;
  /** mux 3.1: on a user message mux added inside a turn, where it came from (`verify`, `stop_hook`, `steering`). */
  origin?: string | null;
  /** mux 3.1: true on a message sent into a running turn (the same fact as origin `steering`). */
  steering?: boolean | null;
}

export interface MuxSessionDetail {
  id: string;
  title: string;
  endpointName: string;
  model: string;
  labels: string[];
  tags: MuxSessionTag[];
  workingDirectory: string;
  messages: MuxChatMessage[];
}

export interface MuxSessionSaveRequest {
  id?: string;
  title?: string;
  endpointName: string;
  model: string;
  labels?: string[];
  tags?: MuxSessionTag[];
  messages: MuxChatMessage[];
}

export interface MuxSessionMetadataPatch {
  addLabels?: string[];
  removeLabels?: string[];
  setTags?: MuxSessionTag[];
  removeTagKeys?: string[];
}

export interface MuxSessionExport {
  format: string;
  filename: string;
  content: string;
}

/** `POST /chat/stream` body. */
export interface MuxChatRequest {
  endpoint: string;
  id?: string;
  workingDirectory?: string | null;
  messages: { role: string; content: string; displayOnly?: boolean }[];
  planMode?: boolean;
  /** Run tools that would prompt without asking; the machine honors it only when this caller may approve tools. */
  autoApproveTools?: boolean;
  /** Stream `ask_user` questions and wait for answers. */
  askUser?: boolean;
}

/** GET /v3.0/api/chat/capabilities: what this caller may do about tool approvals. */
export interface MuxChatCapabilities {
  toolApprovals: boolean;
  autoApproveTools: boolean;
  relayed: boolean;
  reason: string;
}

/** The chat stream's terminal `turn_completed` event: the reply as saved; `id` is the session id. */
export interface MuxTurnCompleted {
  role: string;
  id: string;
  content: string;
  endpoint: string;
  model: string;
  stats?: MuxChatStats;
}

/**
 * Decision values mux accepts: approve once, always for this session, or deny; from mux 3.1 also `always-tool` and
 * `always-pattern[:<glob>]`, which approve and save an allow rule on the machine.
 */
export type MuxApprovalDecision = 'y' | 'always' | 'n' | 'always-tool' | 'always-pattern' | `always-pattern:${string}`;

/** `POST /runs/{runId}/approvals/{toolCallId}` and `/questions/{questionId}/answer` reply. */
export interface MuxRunPromptReply {
  runId: string;
  questionId?: string;
  toolCallId?: string;
  decision?: string;
  accepted: boolean;
}

export interface MuxRunSummary {
  runId: string;
  sessionId: string;
  endpointName: string;
  model: string;
  status: string;
  isTerminal: boolean;
  startedUtc: string;
  completedUtc?: string | null;
  pendingApprovalCount?: number;
  /** ask_user questions waiting for an answer; the run reads `awaiting_approval` while any is pending. */
  pendingQuestionCount?: number;
  /** The waiting ask_user questions with their kind (mux 3.0); absent from older machines. */
  pendingQuestions?: MuxPendingQuestion[];
}

/**
 * An ask_user question's kind: `choice` picks from 2 to 4 options; `confirm` is a yes/no question whose options are the
 * wire labels `Yes` and `No` (never localized; the app shows localized text). A missing kind means `choice`.
 */
export type MuxQuestionKind = 'choice' | 'confirm';

/** A pending ask_user question as the run list reports it. */
export interface MuxPendingQuestion {
  questionId: string;
  question: string;
  /** `choice` or `confirm`; any other value from a newer mux reads as `choice`. */
  kind?: MuxQuestionKind | (string & {}) | null;
  options?: { label: string; description?: string | null }[] | null;
  multiSelect?: boolean | null;
}

export interface MuxRunCancelReply {
  ok: boolean;
  runId: string;
  status: string;
}

export interface MuxHeader {
  key: string;
  value: string;
  valueSet?: boolean;
}

/** `GET /endpoints` item: every editable field, secrets masked (`apiKeySet`, header `valueSet`). */
export interface MuxEndpoint extends MuxRecord {
  name: string;
  adapterType: string;
  baseUrl: string;
  model: string;
  isDefault: boolean;
  maxTokens: number;
  temperature: number;
  contextWindow: number;
  timeoutMs: number;
  autoApproveTools: boolean;
  toolAutoApproveSeconds?: number | null;
  maxAgentIterations?: number | null;
  showThinking: boolean;
  reasoningEffort?: string | null;
  apiKeySet: boolean;
  apiKey?: string | null;
  region?: string | null;
  project?: string | null;
  apiVersion?: string | null;
  authPlacement: string;
  authParameterName?: string | null;
  headers: MuxHeader[];
  syncExclude?: boolean;
}

/** `GET /endpoints/{id}/models`; a backend failure is `502` with the backend's code in `detailCode`. */
export interface MuxModelList {
  name: string;
  id?: string;
  adapterType: string;
  configuredModel: string;
  success: boolean;
  models: string[];
  errorCode?: string | null;
  errorMessage?: string | null;
}

export interface MuxWorkspace {
  path: string;
  name: string;
  source: 'recent' | 'home' | string;
  lastUsedUtc?: string | null;
  sessionCount: number;
}

export interface MuxOverviewNotice {
  level: 'info' | 'warning' | 'success' | string;
  text: string;
}

export interface MuxOverview {
  version: string;
  configDir: string;
  uptime: string;
  authEnabled: boolean;
  endpoints: number;
  defaultEndpoint?: string | null;
  defaultAdapter?: string | null;
  defaultModel?: string | null;
  mcpServers: number;
  prompts: number;
  activePrompt?: string | null;
  subagents: number;
  skillsTotal: number;
  skillsEnabled: number;
  skillsInvalid: number;
  hooks: number;
  commands: number;
  keybindings: number;
  sessions: number;
  totalMessages: number;
  recentSessions: MuxSessionSummary[];
  notices: MuxOverviewNotice[];
}

export interface MuxSkill {
  name: string;
  title: string;
  description: string;
  enabled: boolean;
  valid: boolean;
  mutating: boolean;
  commands: number;
  errors: string[];
  category: string;
  categoryOverridden: boolean;
  fileCategory: string;
  body?: string | null;
}

/** `GET /skills/packs` item; `GET /skills/packs/{id}` adds `skills`. */
export interface MuxSkillPack {
  id: string;
  title?: string;
  description?: string;
  category?: string;
  source?: string;
  license?: string;
  skillCount?: number;
  installedCount?: number;
  skills?: { id: string; description?: string; category?: string; installed?: boolean; fileCount?: number }[] | null;
}

export interface MuxPromptCatalogEntry {
  key: string;
  kind: string;
  scope: string;
  displayName: string;
  description: string;
  placeholders: string[];
  default: string;
  effective: string;
  overridden: boolean;
  editable: boolean;
}

export interface MuxPricingModel {
  inputPerMTok: number;
  cachedInputPerMTok: number;
  outputPerMTok: number;
}

/** `GET /pricing/models` item. */
export interface MuxModelPricing extends MuxPricingModel {
  modelId: string;
  /** mux 3.1: `default`, `file`, `override`, or `provider`. */
  origin?: string | null;
  /** mux 3.1: the provider's name for the model, for a provider price. */
  upstream?: string | null;
}

export interface MuxUsageFilters {
  enabled: boolean;
  endpoints: string[];
  models: string[];
  labels: string[];
  tags: MuxSessionTag[];
}

export type MuxUsageRange = 'hour' | 'day' | 'week' | 'month' | 'quarter' | 'year' | 'all';

/** Usage metrics are rendered generically: numeric fields become rows, nested objects become sections. */
export interface MuxUsageSummary {
  metrics?: Record<string, unknown>;
  [key: string]: unknown;
}

export interface MuxUsageBucket {
  startUtc?: string;
  endUtc?: string;
  metrics?: Record<string, unknown>;
  [key: string]: unknown;
}

export interface MuxCheckpointStatus {
  workingDirectory: string;
  isRepository: boolean;
  canUndo: boolean;
  canRedo: boolean;
}

export interface MuxCheckpointResult {
  restored: boolean;
  label?: string | null;
  canUndo: boolean;
  canRedo: boolean;
}

/**
 * A frame on a machine's `/v3.0/ws`, and the payload of every chat stream event (the stream sends each run envelope
 * under its `eventType`, byte for byte the socket frame). Run envelopes carry `contractVersion`; a run `error`
 * envelope (non-terminal) has it, the stream's terminal `error` (an `ErrorResponse`) does not.
 */
export interface MuxWsFrame {
  eventType: string;
  contractVersion?: number;
  timestampUtc?: string;
  runId?: string;
  sessionId?: string;
  text?: string;
  /** `tool_call_proposed`: `arguments` is the parsed JSON object, or the raw text when it is not JSON. */
  toolCall?: { id?: string; name?: string; arguments?: unknown };
  toolCallId?: string;
  toolName?: string;
  /** `approval_requested`: the arguments as JSON text. */
  arguments?: string;
  toolAutoApproveSeconds?: number;
  /** `approval_requested` (mux 3.1): the pattern an always-allow-pattern answer saves, and the ask rule that asked. */
  suggestedPattern?: string | null;
  matchedRule?: string | null;
  decision?: string;
  elapsedMs?: number;
  /** `tool_call_completed`: the full result; `content` is the parsed JSON object, or the raw text. */
  result?: { toolCallId?: string; success?: boolean; content?: unknown };
  status?: string;
  code?: string;
  errorCode?: string;
  message?: string;
  questionId?: string;
  dismissed?: boolean;
  changedTaskId?: string;
  completedCount?: number;
  totalCount?: number;
  tasks?: { id: string; title: string; status: string }[];
  estimatedTokens?: number;
  /** `steering_undelivered` (mux 3.1): steering messages the run ended without reading. */
  messages?: { text?: string }[];
  /** `session_rewound` (mux 3.1): what the rewind left and cut. */
  messageCount?: number;
  removedCount?: number;
  filesRestored?: boolean;
}

/** `GET /runs/{id}`: one run's counters, current tool, last error, and task plan (kept ~5 minutes after it ends). */
export interface MuxRunTask {
  id: string;
  title: string;
  status: string;
}

export interface MuxRunState extends MuxRunSummary {
  iterationsCompleted: number;
  toolCallCount: number;
  errorCount: number;
  inputTokens: number;
  outputTokens: number;
  totalTokens: number;
  finalEstimatedTokens: number;
  currentToolName?: string | null;
  lastError?: string | null;
  totalTaskCount: number;
  completedTaskCount: number;
  tasks: MuxRunTask[];
}

/** `POST /endpoints/{id}/load`: whether the endpoint's model is ready. */
export interface MuxModelLoad {
  ok: boolean;
  reachable: boolean;
  error?: string | null;
}

/** `GET /context/instructions`: the project instruction files a run in a folder loads. */
export interface MuxInstructions {
  workingDirectory: string;
  enabled: boolean;
  sources: string[];
  droppedSources: string[];
  totalBytes: number;
  truncated: boolean;
  text: string;
}

/** `GET /files/complete`: `@` mention completion. */
export interface MuxFileCompletion {
  workingDirectory: string;
  prefix: string;
  paths: string[];
  mentions: string[];
}

/** `GET /memory`: memories visible from a folder (project first, then global). */
export interface MuxMemory {
  name: string;
  scope: 'project' | 'global' | string;
  description: string;
  content: string;
  createdUtc?: string;
  updatedUtc?: string;
}

export interface MuxMemoryList {
  workingDirectory: string;
  projectKey?: string;
  enabled: boolean;
  memories: MuxMemory[];
}

/** `GET /worktrees`: an isolated git worktree mux made for a subagent or job. */
export interface MuxWorktree {
  name: string;
  path: string;
  branch: string;
  head?: string | null;
  baseCommit?: string | null;
  kind?: string | null;
  createdUtc?: string | null;
  exists: boolean;
  dirty: boolean;
  commitsAhead: number;
}

/** `POST /mcp-servers/{id}/validate`. */
export interface MuxMcpValidation {
  name: string;
  connected: boolean;
  method?: string;
  toolCount: number;
  tools?: string[];
  error?: string | null;
  details?: string | null;
  elapsedMs?: number;
}

/** Usage filters shared by the usage routes (`from`/`to` override `range`). */
export interface MuxUsageQuery {
  range?: MuxUsageRange;
  from?: number;
  to?: number;
  endpoint?: string;
  session?: string;
  model?: string;
  success?: boolean;
  page?: number;
  pageSize?: number;
}

/** `GET /usage/timeseries/split`: one series per dimension value. */
export interface MuxUsageSeries {
  key: string;
  isOther: boolean;
  buckets: { bucketStartUnixMs: number; metrics?: Record<string, unknown> }[];
}

/** `GET /usage/events` page. */
export interface MuxUsageEventsPage {
  items: Record<string, unknown>[];
  totalCount: number;
  pageNumber: number;
  pageSize: number;
}

/** An `ask_user` question (the same frame on the chat stream and the socket), normalized. */
export interface MuxQuestion {
  runId: string;
  questionId: string;
  sessionId?: string;
  question: string;
  /** `confirm` for a yes/no question (answered with the labels `Yes` or `No`); `choice` otherwise. */
  kind: MuxQuestionKind;
  options: { label: string; description?: string }[];
  multiSelect: boolean;
  allowOther: boolean;
  allowSkip: boolean;
  timeoutSeconds: number;
  receivedAt: number;
}

/** An `ask_user` answer: `runId` and `questionId` address `POST /runs/{runId}/questions/{questionId}/answer`. */
export interface MuxAnswer {
  runId: string;
  questionId: string;
  answers: string[];
  other?: string | null;
  skip: boolean;
}

/** The `attachments_resolved` chat event: what `@path` mentions attached to the prompt. */
export interface MuxAttachments {
  attached: { path: string; kind: 'file' | 'directory' | string; bytes?: number; lines?: number; inlined?: boolean }[];
  skipped: { path: string; reason: string }[];
  notes: string[];
  totalBytes: number;
}

/** The `context_compacted` run envelope and the `POST /sessions/{id}/compact` result. */
export interface MuxCompaction {
  compacted?: boolean;
  message?: string;
  endpoint?: string;
  messagesBefore: number;
  messagesAfter: number;
  estimatedTokensBefore: number;
  estimatedTokensAfter: number;
  contextWindow?: number;
  summaryCreated?: boolean;
  strategy?: string;
  reason?: string;
}

/** `GET /processes` item: a background process a tool started. */
export interface MuxProcess {
  id: string;
  name?: string | null;
  command: string;
  workingDirectory?: string | null;
  processId?: number | null;
  startedUtc: string;
  exitedUtc?: string | null;
  running: boolean;
  exitCode?: number | null;
  stoppedByUser?: boolean;
  outputChars?: number;
  unreadChars?: number;
}

/** `GET /processes/{id}/output`. */
export interface MuxProcessOutput {
  id: string;
  command: string;
  text: string;
  running: boolean;
  exitCode?: number | null;
}

export type MuxTrustLevel = 'all' | 'playbooks' | 'ignore' | 'unknown';

/** `GET`/`PUT /trust`. */
export interface MuxTrust {
  workingDirectory: string;
  projectRoot?: string | null;
  level: MuxTrustLevel;
}

export interface MuxSearchProvider extends MuxRecord {
  name: string;
  providerType: string;
  endpoint?: string;
  /** Write-only: blank keeps the stored key. */
  apiKey?: string | null;
  apiKeySet?: boolean;
  enabled: boolean;
  isDefault: boolean;
  timeoutMs?: number;
}

/** `GET /search/settings`: web search settings with every provider (`PUT` changes only the two switches). */
export interface MuxSearchSettings {
  enabled: boolean;
  allowFallback: boolean;
  providers: MuxSearchProvider[];
  providerTypes?: string[];
}

/** `GET /palettes` item: a built-in or custom color palette, fully resolved. `colors` maps role names to hex values. */
export interface MuxPalette {
  id: string;
  name: string;
  dark: boolean;
  builtIn?: boolean;
  base?: string | null;
  colors: Record<string, string | null>;
}

/** `GET`/`PUT /palettes/active`: `active` is `system` or a palette id, absent until one is chosen. */
export interface MuxPaletteActive {
  active?: string | null;
  defaultId: string;
  cursorBlink: boolean;
}

/** `GET /keybindings/commands` item. */
export interface MuxKeybindingCommand {
  commandId: string;
  title: string;
  category: string;
  defaultChord?: string | null;
  effectiveChord?: string | null;
  overridden: boolean;
}
