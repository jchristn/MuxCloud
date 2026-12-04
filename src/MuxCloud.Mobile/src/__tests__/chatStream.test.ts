import { applyChatEvent, toolText, type Turn } from '@/lib/transcript';
import { parseError, toChatEvent } from '@/relay/chatStream';

/**
 * Every event of `POST /v3.0/api/chat/stream`, with payloads shaped like mux 3.0 writes them (ChatEventMapper for the
 * chat-only events, AgentEventSerializer for the run envelopes: camelCase, `eventType` first).
 */
const sse = (event: string, data: object) => ({ event, data: JSON.stringify({ eventType: event, ...data }) });
const run = { contractVersion: 2, timestampUtc: '2026-12-03T10:00:00Z', runId: 'run_1', sessionId: 'ses_1' };

describe('chat stream events (mux 3.0)', () => {
  it('run_accepted carries the run and session ids', () => {
    expect(toChatEvent(sse('run_accepted', { runId: 'run_1', sessionId: 'ses_1' }))).toEqual({ type: 'run_accepted', runId: 'run_1', sessionId: 'ses_1' });
  });

  it('attachments_resolved lists attached and skipped mentions', () => {
    const e = toChatEvent(
      sse('attachments_resolved', {
        attached: [{ path: 'a.txt', kind: 'file', bytes: 12, lines: 2, inlined: true }],
        skipped: [{ path: '@b', reason: 'not found' }],
        notes: ['n'],
        totalBytes: 12,
      }),
    );
    expect(e).toEqual({
      type: 'attachments_resolved',
      attachments: {
        attached: [{ path: 'a.txt', kind: 'file', bytes: 12, lines: 2, inlined: true }],
        skipped: [{ path: '@b', reason: 'not found' }],
        notes: ['n'],
        totalBytes: 12,
      },
    });
    expect(toChatEvent(sse('attachments_resolved', {}))).toEqual({
      type: 'attachments_resolved',
      attachments: { attached: [], skipped: [], notes: [], totalBytes: 0 },
    });
  });

  it('approval_requested is the same frame a /v3.0/ws subscriber gets', () => {
    const e = toChatEvent(
      sse('approval_requested', { ...run, toolCallId: 'tc_1', toolName: 'write_file', arguments: '{"path":"a"}', toolAutoApproveSeconds: 5 }),
    );
    expect(e).toMatchObject({
      type: 'approval_requested',
      approval: { runId: 'run_1', sessionId: 'ses_1', toolCallId: 'tc_1', toolName: 'write_file', arguments: '{"path":"a"}', autoApproveSeconds: 5 },
    });
    expect(toChatEvent(sse('approval_requested', { ...run, toolName: 'x' }))).toBeNull();
  });

  it('ask_user carries the question and needs its ids', () => {
    const e = toChatEvent(
      sse('ask_user', {
        ...run,
        questionId: 'q_1',
        question: 'Which?',
        options: [{ label: 'A', description: 'first' }],
        multiSelect: true,
        allowOther: true,
        allowSkip: true,
        timeoutSeconds: 60,
      }),
    );
    expect(e).toMatchObject({
      type: 'ask_user',
      question: {
        runId: 'run_1',
        questionId: 'q_1',
        question: 'Which?',
        kind: 'choice',
        options: [{ label: 'A', description: 'first' }],
        multiSelect: true,
        timeoutSeconds: 60,
      },
    });
    expect(
      toChatEvent(sse('ask_user', { ...run, questionId: 'q_2', question: 'Delete?', kind: 'confirm', options: [{ label: 'Yes' }, { label: 'No' }] })),
    ).toMatchObject({
      type: 'ask_user',
      question: { kind: 'confirm', options: [{ label: 'Yes' }, { label: 'No' }], multiSelect: false },
    });
    expect(toChatEvent(sse('ask_user', { question: 'no ids' }))).toBeNull();
  });

  it('plan_proposed carries the plan, its steps, and the execution prompt', () => {
    const plan = { title: 'Do it', steps: ['one', 'two'] };
    expect(toChatEvent(sse('plan_proposed', { plan, steps: ['one', 'two'], text: 'Plan: Do it', executionPrompt: 'Execute the plan' }))).toEqual({
      type: 'plan_proposed',
      plan,
      steps: ['one', 'two'],
      text: 'Plan: Do it',
      executionPrompt: 'Execute the plan',
    });
  });

  it('context_compacted carries the before and after sizes', () => {
    const e = toChatEvent(
      sse('context_compacted', { ...run, messagesBefore: 25, messagesAfter: 9, estimatedTokensBefore: 41000, estimatedTokensAfter: 6000, strategy: 'summary' }),
    );
    expect(e?.type === 'context_compacted' && e.compaction.messagesAfter).toBe(9);
  });

  it('passes run envelopes through as run frames, including a run error that is not terminal', () => {
    for (const name of [
      'run_started',
      'assistant_text',
      'assistant_thinking',
      'tool_call_proposed',
      'tool_call_approved',
      'tool_call_completed',
      'heartbeat',
      'context_status',
      'task_plan_updated',
      'hook',
      'run_completed',
    ]) {
      expect(toChatEvent(sse(name, run))).toEqual({ type: 'run_frame', frame: { eventType: name, ...run } });
    }
    expect(toChatEvent(sse('error', { ...run, code: 'llm_error', message: 'retrying' }))).toEqual({
      type: 'run_frame',
      frame: { eventType: 'error', ...run, code: 'llm_error', message: 'retrying' },
    });
  });

  it('turn_completed carries the reply and its stats', () => {
    const reply = {
      role: 'assistant',
      id: 'ses_1',
      content: 'Hi',
      endpoint: 'local',
      model: 'm',
      stats: { ttftMs: 5, streamingMs: 6, totalMs: 11, inputTokens: 1, outputTokens: 2, totalTokens: 3 },
    };
    expect(toChatEvent(sse('turn_completed', reply))).toEqual({ type: 'turn_completed', reply: { eventType: 'turn_completed', ...reply } });
  });

  it('run_canceled names the run', () => {
    expect(toChatEvent(sse('run_canceled', { runId: 'run_1', sessionId: 'ses_1' }))).toEqual({ type: 'run_canceled', runId: 'run_1', sessionId: 'ses_1' });
  });

  it('the terminal error is an ErrorResponse', () => {
    expect(toChatEvent(sse('error', { code: 'UpstreamError', message: 'The model backend failed: x', requestId: 'req_1' }))).toEqual({
      type: 'error',
      code: 'UpstreamError',
      message: 'The model backend failed: x',
      requestId: 'req_1',
    });
    expect(toChatEvent(sse('error', {}))).toEqual({ type: 'error', code: 'InternalServerError', message: 'The run failed.', requestId: undefined });
  });

  it('ignores unknown chat events, 2.x names, and payloads that are not JSON objects', () => {
    expect(toChatEvent(sse('mystery', {}))).toBeNull();
    expect(toChatEvent({ event: 'token', data: '"hi"' })).toBeNull();
    expect(toChatEvent({ event: 'assistant_text', data: 'not json' })).toBeNull();
    expect(toChatEvent({ event: 'assistant_text', data: '"a bare string"' })).toBeNull();
    expect(toChatEvent({ event: 'run_accepted', data: '[1]' })).toBeNull();
  });
});

describe('ErrorResponse before the stream starts', () => {
  it('reads code, message, and requestId', () => {
    expect(parseError(409, '{"code":"Conflict","message":"A run is already active.","requestId":"req_9"}')).toEqual({
      code: 'Conflict',
      message: 'A run is already active.',
      requestId: 'req_9',
    });
  });

  it('falls back to the status for a body that is not an ErrorResponse', () => {
    const r = parseError(502, '<html>bad gateway</html>');
    expect(r.code).not.toBe('');
    expect(r.requestId).toBeUndefined();
    expect(parseError(500, '{"error":"Old2x"}').code).not.toBe('Old2x');
  });
});

describe('applying stream events to a turn', () => {
  const turn = (): Turn => ({ key: 'k', role: 'assistant', content: '', tools: [], pending: true });

  it('streams text, then turn_completed sets the reply, model, and stats', () => {
    const t = turn();
    applyChatEvent(t, { type: 'run_frame', frame: { ...run, eventType: 'assistant_text', text: 'Hel' } as never });
    applyChatEvent(t, { type: 'run_frame', frame: { ...run, eventType: 'assistant_text', text: 'lo' } as never });
    expect(t.content).toBe('Hello');
    applyChatEvent(t, {
      type: 'turn_completed',
      reply: { role: 'assistant', id: 'ses_1', content: 'Hello', endpoint: 'local', model: 'm', stats: { totalTokens: 3 } } as never,
    });
    expect(t).toMatchObject({ content: 'Hello', model: 'm', stats: { totalTokens: 3 } });
    expect(t.pending).toBeFalsy();
  });

  it('a run error envelope leaves the turn running; the terminal error ends it', () => {
    const t = turn();
    applyChatEvent(t, { type: 'run_frame', frame: { ...run, eventType: 'error', code: 'llm_error', message: 'retrying' } as never });
    expect(t.pending).toBe(true);
    expect(t.error).toBeFalsy();
    applyChatEvent(t, { type: 'error', code: 'UpstreamError', message: 'The model backend failed: x' });
    expect(t.error).toBe(true);
    expect(t.pending).toBeFalsy();
    expect(t.content).toContain('The model backend failed: x');
  });

  it('run_canceled ends the turn', () => {
    const t = turn();
    applyChatEvent(t, { type: 'run_canceled', runId: 'run_1', sessionId: 'ses_1' });
    expect(t.pending).toBeFalsy();
  });

  it('a failed tool keeps its full result', () => {
    const t = turn();
    applyChatEvent(t, {
      type: 'run_frame',
      frame: { ...run, eventType: 'tool_call_proposed', toolCall: { id: 'c1', name: 'run', arguments: '{"cmd":"x"}' } } as never,
    });
    applyChatEvent(t, {
      type: 'run_frame',
      frame: {
        ...run,
        eventType: 'tool_call_completed',
        toolCallId: 'c1',
        toolName: 'run',
        elapsedMs: 3,
        result: { toolCallId: 'c1', success: false, content: { exitCode: 1 } },
      } as never,
    });
    expect(t.tools[0]).toMatchObject({ status: 'fail', arguments: '{"cmd":"x"}', result: '{\n  "exitCode": 1\n}' });
  });
});

describe('toolText', () => {
  it('keeps strings and stringifies objects', () => {
    expect(toolText('raw')).toBe('raw');
    expect(toolText({ a: 1 })).toBe('{"a":1}');
    expect(toolText({ a: 1 }, 2)).toBe('{\n  "a": 1\n}');
    expect(toolText(undefined)).toBeUndefined();
  });
});
