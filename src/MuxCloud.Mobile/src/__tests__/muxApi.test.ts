import { ApiClient } from '@dashboard/api';
import { MUX_PAGE_SIZE, muxApi, readAllPages, withQuery } from '@/relay/muxApi';

interface Call {
  method: string;
  url: string;
  body: unknown;
}

/** A relay client whose fetch answers from a script and records every request. */
function fakeApi(answer: (call: Call) => { status?: number; body?: unknown }) {
  const calls: Call[] = [];
  const fetchImpl = (async (input: RequestInfo | URL, init?: RequestInit) => {
    const call = { method: init?.method ?? 'GET', url: String(input), body: init?.body ? JSON.parse(String(init.body)) : undefined };
    calls.push(call);
    const r = answer(call);
    return new Response(r.body === undefined ? null : JSON.stringify(r.body), { status: r.status ?? 200, headers: { 'Content-Type': 'application/json' } });
  }) as typeof fetch;
  const client = new ApiClient({ baseUrl: 'https://app.usemux.ai', authMode: 'bearer', getAccessToken: () => 'tok', fetchImpl });
  return { api: muxApi(client, 'mch_1'), calls };
}

const page = <T>(items: T[], pageNumber: number, totalPages: number) => ({ items, pageNumber, pageSize: MUX_PAGE_SIZE, totalCount: items.length, totalPages });
const base = 'https://app.usemux.ai/m/mch_1/v3.0/api';

describe('paging', () => {
  it('adds query parameters to a path with or without a query', () => {
    expect(withQuery('/a', 'pageNumber', 2)).toBe('/a?pageNumber=2');
    expect(withQuery('/a?x=1', 'pageSize', 1000)).toBe('/a?x=1&pageSize=1000');
  });

  it('reads every page until totalPages', async () => {
    const seen: string[] = [];
    const items = await readAllPages<number>(async (path) => {
      seen.push(path);
      const n = Number(/pageNumber=(\d+)/.exec(path)?.[1]);
      return page([n * 10], n, 3);
    }, '/v3.0/api/runs');
    expect(items).toEqual([10, 20, 30]);
    expect(seen[0]).toBe('/v3.0/api/runs?pageNumber=1&pageSize=1000');
  });

  it('stops on an empty reply', async () => {
    expect(await readAllPages<number>(async () => null as never, '/x')).toEqual([]);
  });
});

describe('mux 3.0 routes', () => {
  it('lists sessions across pages', async () => {
    const { api, calls } = fakeApi((c) => ({ body: page([{ id: c.url.includes('pageNumber=1') ? 'a' : 'b' }], c.url.includes('pageNumber=1') ? 1 : 2, 2) }));
    expect((await api.sessions()).map((s) => s.id)).toEqual(['a', 'b']);
    expect(calls).toHaveLength(2);
  });

  it('approves a tool call and answers a question on the run', async () => {
    const { api, calls } = fakeApi(() => ({ body: { accepted: true } }));
    await api.approve('run_1', 'tc 1', 'y');
    await api.answerQuestion({ runId: 'run_1', questionId: 'q_1', answers: ['A'], skip: false });
    expect(calls[0]).toEqual({ method: 'POST', url: base + '/runs/run_1/approvals/tc%201', body: { decision: 'y' } });
    expect(calls[1]).toEqual({ method: 'POST', url: base + '/runs/run_1/questions/q_1/answer', body: { answers: ['A'], other: null, skip: false } });
  });

  it('changes one endpoint with PATCH and sets one keybinding', async () => {
    const { api, calls } = fakeApi(() => ({ body: {} }));
    await api.patchEndpoint('ep_1', { reasoningEffort: 'high' });
    await api.setKeybinding('mux.save', 'ctrl+s');
    await api.resetKeybinding('mux.save');
    expect(calls.map((c) => c.method + ' ' + c.url.slice(base.length))).toEqual([
      'PATCH /endpoints/ep_1',
      'PUT /keybindings/mux.save',
      'DELETE /keybindings/mux.save',
    ]);
    expect(calls[0].body).toEqual({ reasoningEffort: 'high' });
    expect(calls[1].body).toEqual({ chord: 'ctrl+s' });
  });

  it('reads a 502 from the endpoint backend as a failed result', async () => {
    const { api } = fakeApi(() => ({ status: 502, body: { code: 'UpstreamError', message: 'unreachable', detailCode: 'ConnectionRefused' } }));
    expect(await api.endpointModels('ep_1')).toMatchObject({ success: false, models: [], errorCode: 'ConnectionRefused', errorMessage: 'unreachable' });
    expect(await api.loadModel('ep_1')).toEqual({ ok: false, reachable: false, error: 'unreachable' });
  });

  it('throws other ErrorResponses with their code', async () => {
    const { api } = fakeApi(() => ({ status: 409, body: { code: 'Conflict', message: 'in use', requestId: 'req_1' } }));
    await expect(api.createPalette({ id: 'x', name: 'X', dark: true, colors: {} })).rejects.toMatchObject({ status: 409, code: 'Conflict' });
  });
});
