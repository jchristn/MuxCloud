import { ApiClient, ApiError, relayError } from '@dashboard/api';
import { usageParams } from '@/lib/usage';
import { settingsPatch } from '@/lib/settingsPatch';
import { listAll, MachineApi, MUX_PAGE_SIZE } from '@/relay/machineApi';
import { recordOps } from '@/relay/records';

interface Call {
  method: string;
  url: string;
  body: unknown;
  headers: Record<string, string>;
}

/** A machine client whose fetch answers from a script and records every request. */
function fakeApi(answer: (call: Call) => { status?: number; body?: unknown }) {
  const calls: Call[] = [];
  const fetchImpl = (async (input: RequestInfo | URL, init?: RequestInit) => {
    const call = {
      method: init?.method ?? 'GET',
      url: String(input),
      body: init?.body ? JSON.parse(String(init.body)) : undefined,
      headers: (init?.headers ?? {}) as Record<string, string>,
    };
    calls.push(call);
    const r = answer(call);
    return new Response(r.body === undefined ? null : JSON.stringify(r.body), { status: r.status ?? 200, headers: { 'Content-Type': 'application/json' } });
  }) as typeof fetch;
  const client = new ApiClient({ baseUrl: 'https://app.usemux.ai', authMode: 'bearer', getAccessToken: () => 'tok', client: 'mobile/3.0.0', fetchImpl });
  return { api: new MachineApi(client, 'mch_1'), calls };
}

const page = <T>(items: T[], pageNumber: number, totalPages: number) => ({ items, pageNumber, pageSize: MUX_PAGE_SIZE, totalCount: items.length, totalPages });
const base = 'https://app.usemux.ai/m/mch_1/v3.0/api';

describe('machine calls through @mux/sdk', () => {
  it('reach the relay with the cloud bearer token and X-Mux-Client', async () => {
    const { api, calls } = fakeApi(() => ({ body: { id: 'ses_1', messages: [] } }));
    await api.sessions.getSession('ses 1');
    expect(calls[0].url).toBe(base + '/sessions/ses%201');
    expect(calls[0].headers.Authorization).toBe('Bearer tok');
    expect(calls[0].headers['X-Mux-Client']).toBe('mobile/3.0.0');
    expect(api.machineId).toBe('mch_1');
  });

  it('lists every page until totalPages', async () => {
    const { api, calls } = fakeApi((c) => {
      const n = Number(new URL(c.url).searchParams.get('pageNumber'));
      return { body: page([{ id: 'r' + n }], n, 3) };
    });
    const sessions = await listAll((q) => api.sessions.listSessions(q));
    expect(sessions.map((s) => s.id)).toEqual(['r1', 'r2', 'r3']);
    expect(new URL(calls[0].url).searchParams.get('pageSize')).toBe(String(MUX_PAGE_SIZE));
  });

  it('approves a tool call and answers a question on the run', async () => {
    const { api, calls } = fakeApi(() => ({ body: { accepted: true } }));
    await api.chat.decideRunApproval('run_1', 'tc 1', { runId: 'run_1', toolCallId: 'tc 1', decision: 'y' });
    await api.answerQuestion({ runId: 'run_1', questionId: 'q_1' }, { answers: ['A'], skip: false });
    await api.answerQuestion({ runId: 'run_1', questionId: 'q_2' }, { answers: ['A'], other: 'free', skip: true });
    expect(calls[0]).toMatchObject({ method: 'POST', url: base + '/runs/run_1/approvals/tc%201', body: { decision: 'y' } });
    expect(calls[1]).toMatchObject({ method: 'POST', url: base + '/runs/run_1/questions/q_1/answer', body: { runId: 'run_1', questionId: 'q_1', answers: ['A'], skip: false } });
    expect(calls[2].body).toEqual({ runId: 'run_1', questionId: 'q_2', answers: [], skip: true });
  });

  it('changes one endpoint with PATCH and sets and resets one keybinding', async () => {
    const { api, calls } = fakeApi(() => ({ body: {} }));
    await api.endpoints.patchEndpoint('ep_1', { reasoningEffort: 'high' });
    await api.keybindings.setKeybinding('mux.save', { commandId: 'mux.save', chord: 'ctrl+s' });
    await api.keybindings.resetKeybinding('mux.save');
    expect(calls.map((c) => c.method + ' ' + c.url.slice(base.length))).toEqual(['PATCH /endpoints/ep_1', 'PUT /keybindings/mux.save', 'DELETE /keybindings/mux.save']);
    expect(calls[0].body).toEqual({ reasoningEffort: 'high' });
  });

  it("reads the machine's error unchanged and converts it for the shared helpers", async () => {
    const { api } = fakeApi(() => ({ status: 409, body: { code: 'Conflict', message: 'in use', requestId: 'req_1' } }));
    const failure = await api.palettes.createPalette({ id: 'x', name: 'X', dark: true, colors: {} }).catch((e: unknown) => e);
    const converted = relayError(failure);
    expect(converted).toBeInstanceOf(ApiError);
    expect(converted).toMatchObject({ status: 409, code: 'Conflict', requestId: 'req_1' });
  });
});

describe('record collections', () => {
  it('map each editor segment to its SDK group', async () => {
    const { api, calls } = fakeApi(() => ({ body: page([], 1, 1) }));
    const routes: Record<string, string> = {
      endpoints: '/endpoints',
      mcp: '/mcp-servers',
      prompts: '/prompts',
      subagents: '/subagents',
      hooks: '/hooks',
      commands: '/commands',
    };
    for (const segment of Object.keys(routes)) await recordOps(api, segment)!.list();
    expect(calls.map((c) => new URL(c.url).pathname.slice('/m/mch_1/v3.0/api'.length))).toEqual(Object.values(routes));
    expect(recordOps(api, 'unknown')).toBeNull();
  });

  it('change an endpoint with PATCH and replace other records with PUT', async () => {
    const { api, calls } = fakeApi(() => ({ body: {} }));
    await recordOps(api, 'endpoints')!.replace('ep_1', { name: 'a' });
    await recordOps(api, 'mcp')!.replace('m_1', { name: 'b' });
    await recordOps(api, 'hooks')!.remove('h_1');
    expect(calls.map((c) => c.method)).toEqual(['PATCH', 'PUT', 'DELETE']);
  });
});

describe('settings patch', () => {
  it('sends only what changed, nested objects field by field and arrays whole', () => {
    const before = { theme: 'dark', cloud: { enabled: true, url: 'a' }, list: [1, 2], keep: 1 };
    const after = { theme: 'light', cloud: { enabled: true, url: 'b' }, list: [1, 2, 3], keep: 1 };
    expect(settingsPatch(before, after)).toEqual({ theme: 'light', cloud: { url: 'b' }, list: [1, 2, 3] });
  });

  it('is null when nothing changed, and sends a new key or a value turned into an object', () => {
    expect(settingsPatch({ a: { b: 1 } }, { a: { b: 1 } })).toBeNull();
    expect(settingsPatch({ a: 1 }, { a: 1, b: null })).toEqual({ b: null });
    expect(settingsPatch({ a: 1 }, { a: { x: 1 } })).toEqual({ a: { x: 1 } });
  });
});

describe('usage query', () => {
  it('sends an explicit window as ISO 8601 instead of the range', () => {
    expect(usageParams('day', { from: 0, to: 86_400_000, endpoint: 'e', page: 2, pageSize: 50 })).toEqual({
      fromUtc: '1970-01-01T00:00:00.000Z',
      toUtc: '1970-01-02T00:00:00.000Z',
      endpoint: 'e',
      pageNumber: 2,
      pageSize: 50,
    });
  });

  it('falls back to the range and keeps the filters', () => {
    expect(usageParams('week', { session: 's', model: 'm', success: false })).toEqual({ range: 'week', session: 's', model: 'm', success: false });
    expect(usageParams('week', { range: 'month' })).toEqual({ range: 'month' });
  });
});
