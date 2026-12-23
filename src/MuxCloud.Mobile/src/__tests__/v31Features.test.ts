import { ApiError } from '@dashboard/api';
import { moveRow, ruleChoices, ruleRows, rulesRequest, ruleSummary } from '@/lib/approvalRules';
import { defaultSelection, groupBySource, importRequest, reasonKey, type ImportCandidate } from '@/lib/mcpImport';
import { canDeletePricing, originKey, pricingRows, pricingWrites, sourceNotices } from '@/lib/pricing';
import { reloadOnRewind, retryFailureKey, retryNoticeKey, turnsAfterRetry } from '@/lib/retry';
import { joinQueued, splitAtSteer, steeredText, steerFailure, undeliveredTexts } from '@/lib/steering';
import { approvalFromFrame, historyForRequest, retryTurnKey, turnsFromDetail, type Turn } from '@/lib/transcript';
import type { MuxChatMessage, MuxModelPricing, MuxSessionDetail, MuxWsFrame } from '@/types/mux';

const frame = (fields: object) => fields as unknown as MuxWsFrame;
const conflict = (detailCode: string, message = 'conflict') => new ApiError(409, 'Conflict', message, null, { code: 'Conflict', detailCode });

describe('approval rules on approval cards (mux 3.1)', () => {
  it('reads suggestedPattern and matchedRule, and knows a 3.1 frame by its keys', () => {
    const a = approvalFromFrame(
      frame({ eventType: 'approval_requested', runId: 'r', toolCallId: 'c', toolName: 'read_file', suggestedPattern: 'src/**', matchedRule: '#2 ask read_file ".env*" (user)' }),
      0,
    );
    expect(a).toMatchObject({ suggestedPattern: 'src/**', matchedRule: '#2 ask read_file ".env*" (user)', rulesSupported: true });
    const empty = approvalFromFrame(frame({ eventType: 'approval_requested', runId: 'r', toolCallId: 'c', toolName: 'x', suggestedPattern: null, matchedRule: null }), 0);
    expect(empty).toMatchObject({ suggestedPattern: undefined, matchedRule: undefined, rulesSupported: true });
    const old = approvalFromFrame(frame({ eventType: 'approval_requested', runId: 'r', toolCallId: 'c', toolName: 'x' }), 0);
    expect(old?.rulesSupported).toBe(false);
  });

  it('offers Always allow {tool}, and Always allow {pattern} only with a suggestion', () => {
    expect(ruleChoices({ toolName: 'run_process', rulesSupported: true })).toEqual([
      { decision: 'always-tool', labelKey: 'mobile.approval.alwaysTool', values: { tool: 'run_process' }, testID: 'approve-always-tool' },
    ]);
    const both = ruleChoices({ toolName: 'run_process', suggestedPattern: ' npm test* ', rulesSupported: true });
    expect(both.map((c) => c.decision)).toEqual(['always-tool', 'always-pattern:npm test*']);
    expect(both[1].values).toEqual({ pattern: 'npm test*' });
  });

  it('offers no rule answers to an older mux (it would deny) or for an unnamed tool', () => {
    expect(ruleChoices({ toolName: 'run_process', suggestedPattern: 'x' })).toEqual([]);
    expect(ruleChoices({ toolName: '', rulesSupported: true })).toEqual([]);
  });
});

describe('approval rules screen helpers', () => {
  it('round-trips rules, dropping blank tools and nulling blanks; hard only on deny', () => {
    const rows = ruleRows([
      { tool: 'read_file', pattern: '.env*', action: 'ask', hard: false, source: 'user', applied: true },
      { tool: 'run_process', pattern: null, action: 'hard-deny', hard: false, description: 'no', source: 'user', applied: true },
      { tool: 'x', action: 'weird', hard: true },
    ]);
    expect(rows.map((r) => [r.action, r.hard])).toEqual([
      ['ask', false],
      ['deny', true],
      ['ask', true],
    ]);
    const body = rulesRequest([...rows, { tool: '  ', pattern: '', action: 'allow', hard: false, description: '' }]);
    expect(body.rules).toEqual([
      { tool: 'read_file', pattern: '.env*', action: 'ask', hard: false, description: null },
      { tool: 'run_process', pattern: null, action: 'deny', hard: true, description: 'no' },
      { tool: 'x', pattern: null, action: 'ask', hard: false, description: null },
    ]);
  });

  it('moves rows and summarizes rules', () => {
    expect(moveRow(['a', 'b', 'c'], 1, -1)).toEqual(['b', 'a', 'c']);
    expect(moveRow(['a', 'b', 'c'], 2, 1)).toEqual(['a', 'b', 'c']);
    expect(moveRow(['a'], 5, -1)).toEqual(['a']);
    expect(ruleSummary({ tool: 'run_process', pattern: 'rm -rf *', action: 'deny', hard: true })).toBe('deny run_process "rm -rf *" (hard)');
    expect(ruleSummary({ tool: '*', action: 'allow', hard: false })).toBe('allow *');
  });
});

describe('pricing (mux 3.1)', () => {
  const stored: MuxModelPricing[] = [
    { modelId: 'a', inputPerMTok: 1, cachedInputPerMTok: 0, outputPerMTok: 2, origin: 'provider', upstream: 'vendor/a' },
    { modelId: 'b', inputPerMTok: 1, cachedInputPerMTok: 0, outputPerMTok: 2, origin: 'file' },
    { modelId: 'c', inputPerMTok: 1, cachedInputPerMTok: 0, outputPerMTok: 2, origin: 'default' },
    { modelId: 'd', inputPerMTok: 1, cachedInputPerMTok: 0, outputPerMTok: 2 },
  ];

  it('rows carry origin and upstream; only file, override, new, and older-mux rows can be deleted', () => {
    const rows = pricingRows(stored);
    expect(rows[0]).toMatchObject({ origin: 'provider', upstream: 'vendor/a' });
    expect(rows.map(canDeletePricing)).toEqual([false, true, false, true]);
    expect(canDeletePricing({ origin: 'override' })).toBe(true);
    expect(canDeletePricing({})).toBe(true);
  });

  it('never deletes a provider or built-in price that left the list, and saves an edit as a write', () => {
    const rows = pricingRows(stored).filter((r) => r.model === 'a');
    rows[0].output = '3';
    expect(pricingWrites(stored, rows)).toEqual([
      { kind: 'set', modelId: 'a', prices: { inputPerMTok: 1, cachedInputPerMTok: 0, outputPerMTok: 3 } },
      { kind: 'delete', modelId: 'b' },
      { kind: 'delete', modelId: 'd' },
    ]);
  });

  it('maps origins to badge keys', () => {
    expect(['default', 'file', 'override', 'provider', 'other', undefined].map((o) => originKey(o))).toEqual([
      'mobile.pricing.origin.default',
      'mobile.pricing.origin.file',
      'mobile.pricing.origin.override',
      'mobile.pricing.origin.provider',
      null,
      null,
    ]);
  });

  it('lists source notices: error first, then fallback, then stale (remote only)', () => {
    expect(sourceNotices({ remote: true, usingFallback: true, stale: true, lastError: 'timeout' }).map((n) => n.key)).toEqual([
      'mobile.pricing.lastError',
      'mobile.pricing.usingFallback',
      'mobile.pricing.stale',
    ]);
    expect(sourceNotices({ remote: false, usingFallback: false, stale: true, lastError: null })).toEqual([]);
  });
});

describe('retry (mux 3.1)', () => {
  it('says whether files were restored', () => {
    expect(retryNoticeKey({ isRepository: false, filesRestored: false, filesSkipped: false })).toBe('mobile.chat.retryConversationOnly');
    expect(retryNoticeKey({ isRepository: true, filesRestored: true, filesSkipped: false })).toBe('mobile.chat.retryFiles');
    expect(retryNoticeKey({ isRepository: true, filesRestored: false, filesSkipped: true })).toBe('mobile.chat.retrySkipped');
    expect(retryNoticeKey({ isRepository: true, filesRestored: false, filesSkipped: false })).toBeNull();
  });

  it('localizes 409s and treats 404 and 405 as update-mux', () => {
    expect(retryFailureKey(new ApiError(409, 'Conflict', 'A run is in progress for this conversation.'))).toBe('mobile.chat.retryBusy');
    expect(retryFailureKey(new ApiError(409, 'Conflict', 'This conversation has no turn to retry.'))).toBe('mobile.chat.retryNothing');
    expect(retryFailureKey(new ApiError(404, 'NotFound', 'x'))).toBe('mobile.common.unsupported');
    expect(retryFailureKey(new ApiError(405, 'MethodNotAllowed', 'x'))).toBe('mobile.common.unsupported');
    expect(retryFailureKey(new ApiError(500, 'Internal', 'x'))).toBeNull();
    expect(retryFailureKey(new Error('offline'))).toBeNull();
  });

  it('shows the returned messages as the transcript', () => {
    const messages: MuxChatMessage[] = [
      { role: 'user', content: 'one' },
      { role: 'assistant', content: 'reply' },
    ];
    expect(turnsAfterRetry(null, messages).map((x) => x.content)).toEqual(['one', 'reply']);
    const detail = { id: 's', messages: [{ role: 'user', content: 'old' }] } as unknown as MuxSessionDetail;
    expect(turnsAfterRetry(detail, messages)).toHaveLength(2);
  });

  it('retries the last prompt the person typed: turns with an origin belong to the turn before', () => {
    const turns = turnsFromDetail({
      id: 's',
      messages: [
        { role: 'user', content: 'fix it' },
        { role: 'assistant', content: 'working' },
        { role: 'user', content: 'also tests', origin: 'steering' },
        { role: 'user', content: 'verify failed', origin: 'verify' },
        { role: 'user', content: 'legacy steer', steering: true },
        { role: 'assistant', content: 'done' },
      ],
    } as unknown as MuxSessionDetail);
    expect(turns.map((x) => x.origin)).toEqual([undefined, undefined, 'steering', 'verify', 'steering', undefined]);
    expect(retryTurnKey(turns)).toBe(turns[0].key);
    expect(historyForRequest(turns)[2]).toEqual({ role: 'user', content: 'also tests', origin: 'steering' });
    expect(retryTurnKey([{ key: 'a', role: 'assistant', content: '', tools: [] } as Turn])).toBeNull();
  });
});

describe('steering (mux 3.1)', () => {
  it('maps steer failures', () => {
    expect(steerFailure(conflict('RunFinished'))).toEqual({ kind: 'queue' });
    expect(steerFailure(conflict('SteeringFull'))).toEqual({ kind: 'full' });
    expect(steerFailure(conflict('RunNotSteerable'))).toEqual({ kind: 'unavailable' });
    expect(steerFailure(new ApiError(404, 'NotFound', 'unknown run'))).toEqual({ kind: 'unavailable' });
    expect(steerFailure(new ApiError(405, 'MethodNotAllowed', 'old mux'))).toEqual({ kind: 'unavailable' });
    const other = new ApiError(500, 'Internal', 'x');
    expect(steerFailure(other)).toEqual({ kind: 'error', error: other });
    const plain = new Error('offline');
    expect(steerFailure(plain)).toEqual({ kind: 'error', error: plain });
  });

  it('reads run_steered and steering_undelivered frames', () => {
    expect(steeredText(frame({ eventType: 'run_steered', text: 'also tests', steeringId: 's1', iteration: 2 }))).toBe('also tests');
    expect(steeredText(frame({ eventType: 'run_steered' }))).toBe('');
    expect(steeredText(frame({ eventType: 'run_started' }))).toBeNull();
    expect(undeliveredTexts(frame({ eventType: 'steering_undelivered', messages: [{ text: ' a ' }, { text: '' }, {}, { text: 'b' }] }))).toEqual(['a', 'b']);
    expect(undeliveredTexts(frame({ eventType: 'steering_undelivered' }))).toEqual([]);
    expect(undeliveredTexts(frame({ eventType: 'run_steered' }))).toBeNull();
  });

  it('joins queued texts into one prompt', () => {
    expect(joinQueued(['a', ' ', 'b '])).toBe('a\n\nb');
    expect(joinQueued([' '])).toBeNull();
  });
});

describe('MCP import (mux 3.1)', () => {
  const c = (id: string, fields: Partial<ImportCandidate> = {}): ImportCandidate => ({
    id,
    name: id,
    sourceName: 'Cursor',
    sourceKey: 'cursor:user',
    scope: 'user',
    status: 'new',
    importable: true,
    secrets: [],
    ...fields,
  });

  it('localizes every reason code and falls back for unknown ones', () => {
    const codes = ['duplicate-name', 'duplicate-definition', 'duplicate-in-scan', 'sse-unsupported', 'unknown-transport', 'disabled', 'incomplete', 'bad-url'];
    expect(codes.map(reasonKey).every((k) => k?.startsWith('mobile.mcpImport.reason.'))).toBe(true);
    expect(new Set(codes.map(reasonKey)).size).toBe(8);
    expect(reasonKey('future-code')).toBeNull();
    expect(reasonKey(null)).toBeNull();
  });

  it('checks new user servers by default, not project ones, skipped ones, or declined sources', () => {
    const list = [c('a'), c('b', { scope: 'project' }), c('c', { importable: false, status: 'duplicate' }), c('d', { sourceKey: 'vscode:user' })];
    expect(defaultSelection(list, [{ sourceKey: 'vscode:user', sourceName: 'VS Code', scope: 'user', exists: true, decision: 'declined' }])).toEqual(['a']);
  });

  it('groups by source and builds the import body', () => {
    const list = [c('a'), c('b', { sourceKey: 'vscode:user', sourceName: 'VS Code' }), c('c'), c('x', { importable: false })];
    expect(groupBySource(list).map((g) => [g.sourceName, g.items.map((i) => i.id)])).toEqual([
      ['Cursor', ['a', 'c', 'x']],
      ['VS Code', ['b']],
    ]);
    expect(importRequest(list, ['a', 'x', 'b'], ['a', 'c'], ['vscode:user', 'vscode:user'])).toEqual({
      candidates: ['a', 'b'],
      includeSecrets: ['a'],
      decline: ['vscode:user'],
      remember: true,
    });
  });
});

describe('run_steered in this screen\'s own turn', () => {
  it('ends the reply, adds a steering bubble, and opens a new reply on the same run', () => {
    let n = 0;
    const reply: Turn = { key: 'r1', role: 'assistant', content: 'half', tools: [{ id: 't', name: 'x', status: 'ok' }], pending: true, runId: 'run_1' };
    const { done, bubble, next } = splitAtSteer(reply, 'also tests', () => 'k' + ++n);
    expect(done).toMatchObject({ key: 'r1', content: 'half', pending: false });
    expect(done.tools).not.toBe(reply.tools);
    expect(bubble).toEqual({ key: 'k1', role: 'user', content: 'also tests', tools: [], origin: 'steering' });
    expect(next).toEqual({ key: 'k2', role: 'assistant', content: '', tools: [], pending: true, runId: 'run_1' });
  });
});

describe('session_rewound for mirrors', () => {
  it('reloads for a rewind from another surface, not while streaming or right after this screen\'s own retry', () => {
    expect(reloadOnRewind(false, 0, 50000)).toBe(true);
    expect(reloadOnRewind(true, 0, 50000)).toBe(false);
    expect(reloadOnRewind(false, 45000, 50000)).toBe(false);
    expect(reloadOnRewind(false, 40000, 50000)).toBe(true);
  });
});
