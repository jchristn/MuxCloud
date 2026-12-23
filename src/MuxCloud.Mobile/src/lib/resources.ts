import type { FieldHints } from '@/components/ObjectForm';

export const ADAPTER_TYPES = ['ollama', 'ollama-cloud', 'openai', 'openai-compatible', 'vllm', 'anthropic', 'gemini', 'azure-openai', 'vertex', 'bedrock', 'xai'];
export const REASONING_EFFORTS = ['none', 'minimal', 'low', 'medium', 'high', 'xhigh', 'max'];
export const HOOK_EVENTS = ['session-start', 'user-prompt-submit', 'pre-tool-use', 'post-tool-use', 'stop', 'session-end'];

/** A mux configuration collection edited with the generic collection editor. */
export interface CollectionResource {
  /** Route segment under /machines/{id}/manage/. */
  segment: string;
  /** Catalog key for the title (under mobile.manage.*). */
  titleKey: string;
  introKey: string;
  path: string;
  keyField: string;
  template: Record<string, unknown>;
  hints: FieldHints;
  subtitle: (item: Record<string, unknown>) => string;
}

const s = (v: unknown) => (v === null || v === undefined ? '' : String(v));

/** Every record carries its id and revision; neither is edited by hand. */
const RECORD_HINTS: FieldHints = { id: { hidden: true }, revision: { hidden: true } };

/**
 * Every collection the local mux dashboard edits, with the same templates the dashboard uses for "Add". Field names are
 * mux's own (camelCase on the wire). Each is a record collection: `GET {path}` pages, `POST {path}` creates,
 * `PUT {path}/{id}` replaces (endpoints: `PATCH`), and `DELETE {path}/{id}` deletes one record.
 */
export const COLLECTIONS: CollectionResource[] = [
  {
    segment: 'endpoints',
    titleKey: 'mobile.manage.endpoints',
    introKey: 'mobile.manage.endpointsIntro',
    path: '/v3.0/api/endpoints',
    keyField: 'name',
    template: {
      name: '',
      adapterType: 'ollama',
      baseUrl: 'http://127.0.0.1:11434',
      model: '',
      isDefault: false,
      maxTokens: 4096,
      temperature: 0.7,
      contextWindow: 32768,
      timeoutMs: 120000,
      autoApproveTools: false,
      toolAutoApproveSeconds: null,
      maxAgentIterations: null,
      showThinking: false,
      reasoningEffort: null,
      apiKey: null,
      region: null,
      project: null,
      apiVersion: null,
      authPlacement: 'bearer',
      authParameterName: null,
      headers: [],
    },
    hints: {
      ...RECORD_HINTS,
      adapterType: { options: ADAPTER_TYPES },
      reasoningEffort: { options: REASONING_EFFORTS, nullable: true },
      apiKey: { secret: true, nullable: true, hint: 'Leave empty to keep the saved key.' },
      apiKeySet: { readOnly: true },
      authPlacement: { options: ['bearer', 'header', 'query'] },
      headers: { itemTemplate: { key: '', value: '' } },
      'headers.valueSet': { hidden: true },
      'headers.value': { secret: true },
      region: { nullable: true },
      project: { nullable: true },
      apiVersion: { nullable: true },
      authParameterName: { nullable: true },
    },
    subtitle: (i) => [s(i.adapterType), s(i.model), s(i.baseUrl)].filter(Boolean).join(' · '),
  },
  {
    segment: 'mcp',
    titleKey: 'mobile.manage.mcp',
    introKey: 'mobile.manage.mcpIntro',
    path: '/v3.0/api/mcp-servers',
    keyField: 'name',
    template: { name: '', transport: 'stdio', command: '', args: [], env: [], url: null, mcpPath: null, authType: 'none', authHeader: null, authSecret: null },
    hints: {
      ...RECORD_HINTS,
      transport: { options: ['stdio', 'http'] },
      authType: { options: ['none', 'bearer', 'header'] },
      authSecret: { secret: true, nullable: true },
      authSecretSet: { readOnly: true },
      env: { hint: 'KEY=value, one per line.' },
      url: { nullable: true },
      mcpPath: { nullable: true },
      authHeader: { nullable: true },
      command: { nullable: true },
    },
    subtitle: (i) => (s(i.transport) === 'http' ? s(i.url) : [s(i.command), ...((i.args as string[]) ?? [])].join(' ')),
  },
  {
    segment: 'prompts',
    titleKey: 'mobile.manage.prompts',
    introKey: 'mobile.manage.promptsIntro',
    path: '/v3.0/api/prompts',
    keyField: 'name',
    template: { name: '', isActive: false, systemPrompt: '', toolsDisabledPrompt: null, compactionPrompt: null },
    hints: {
      ...RECORD_HINTS,
      systemPrompt: { multiline: true },
      toolsDisabledPrompt: { multiline: true, nullable: true },
      compactionPrompt: { multiline: true, nullable: true },
    },
    subtitle: (i) => s(i.systemPrompt).slice(0, 80),
  },
  {
    segment: 'subagents',
    titleKey: 'mobile.manage.subagents',
    introKey: 'mobile.manage.subagentsIntro',
    path: '/v3.0/api/subagents',
    keyField: 'name',
    template: { name: '', description: '', systemPrompt: '', endpointName: null, allowedTools: [], maxIterations: null, isolation: null },
    hints: {
      ...RECORD_HINTS,
      systemPrompt: { multiline: true },
      endpointName: { nullable: true },
      isolation: { options: ['none', 'worktree'], nullable: true },
    },
    subtitle: (i) => s(i.description),
  },
  {
    segment: 'hooks',
    titleKey: 'mobile.manage.hooks',
    introKey: 'mobile.manage.hooksIntro',
    path: '/v3.0/api/hooks',
    keyField: 'name',
    template: { name: '', event: 'session-start', matcher: '', command: '', args: [], blocking: false, timeoutMs: 15000 },
    hints: { ...RECORD_HINTS, event: { options: HOOK_EVENTS } },
    subtitle: (i) => [s(i.event), s(i.command)].filter(Boolean).join(' · '),
  },
  {
    segment: 'commands',
    titleKey: 'mobile.manage.commands',
    introKey: 'mobile.manage.commandsIntro',
    path: '/v3.0/api/commands',
    keyField: 'name',
    template: { name: '', description: '', command: '', args: [], timeoutMs: 30000 },
    hints: RECORD_HINTS,
    subtitle: (i) => s(i.description) || s(i.command),
  },
];

export function collectionFor(segment: string): CollectionResource | undefined {
  return COLLECTIONS.find((c) => c.segment === segment);
}

/** Bespoke management screens (not generic collections), in menu order. */
export const SCREENS = ['settings', 'rules', 'routing', 'catalog', 'skills', 'search', 'keybindings', 'memory', 'worktrees', 'processes', 'usage', 'pricing', 'palettes'] as const;
