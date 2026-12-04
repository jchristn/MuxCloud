import { addQuestion, CONFIRM_NO, CONFIRM_YES, formatClock, hasConfirmQuestion, questionFrom, questionKind, questionSecondsLeft } from '@/lib/questions';
import { applyChatEvent, type Turn } from '@/lib/transcript';

describe('ask_user questions', () => {
  // ChatEventMapper.ToAskUserEvent: a run frame (contractVersion, eventType, timestampUtc, runId, sessionId) plus the question.
  const stream = {
    contractVersion: 2,
    eventType: 'ask_user',
    timestampUtc: '2026-12-03T10:00:00Z',
    runId: 'r1',
    sessionId: 's1',
    questionId: 'q1',
    question: 'Which database?',
    options: [
      { label: 'Postgres', description: 'Server database' },
      { label: 'SQLite', description: '' },
    ],
    multiSelect: false,
    allowOther: true,
    allowSkip: true,
    timeoutSeconds: 900,
  };

  it('normalizes the chat stream event', () => {
    const q = questionFrom(stream, 1000);
    expect(q).toEqual({
      runId: 'r1',
      questionId: 'q1',
      sessionId: 's1',
      question: 'Which database?',
      kind: 'choice',
      options: [
        { label: 'Postgres', description: 'Server database' },
        { label: 'SQLite', description: undefined },
      ],
      multiSelect: false,
      allowOther: true,
      allowSkip: true,
      timeoutSeconds: 900,
      receivedAt: 1000,
    });
  });

  it('normalizes the run frame (camelCase) and needs both ids', () => {
    const q = questionFrom(
      { eventType: 'ask_user', runId: 'r', sessionId: 's', questionId: 'q', question: 'Pick', options: [{ label: 'A' }], multiSelect: true },
      0,
    );
    expect(q?.sessionId).toBe('s');
    expect(q?.multiSelect).toBe(true);
    expect(q?.allowOther).toBe(true);
    expect(questionFrom({ runId: 'r' }, 0)).toBeNull();
    expect(questionFrom(null, 0)).toBeNull();
  });

  it('reads kind: confirm gets Yes then No and single select; missing or unknown kind is choice', () => {
    const confirm = questionFrom({ ...stream, kind: 'confirm', options: [{ label: 'Yes' }, { label: 'No' }], multiSelect: true }, 0)!;
    expect(confirm.kind).toBe('confirm');
    expect(confirm.options.map((o) => o.label)).toEqual([CONFIRM_YES, CONFIRM_NO]);
    expect(confirm.multiSelect).toBe(false);
    expect(questionFrom({ ...stream, kind: 'confirm', options: [] }, 0)!.options.map((o) => o.label)).toEqual(['Yes', 'No']);
    expect(questionFrom(stream, 0)!.kind).toBe('choice');
    expect(questionFrom({ ...stream, kind: 'poll' }, 0)!.kind).toBe('choice');
    expect(questionKind('CONFIRM')).toBe('confirm');
    expect(questionKind(undefined)).toBe('choice');
  });

  it("spots a yes/no question among a run summary's pending questions", () => {
    expect(hasConfirmQuestion([{ questionId: 'q', question: 'Delete?', kind: 'confirm' }])).toBe(true);
    expect(
      hasConfirmQuestion([
        { questionId: 'q', question: 'Which?', kind: 'choice' },
        { questionId: 'r', question: 'Old' },
      ]),
    ).toBe(false);
    expect(hasConfirmQuestion(undefined)).toBe(false);
  });

  it('counts down and dedupes replayed questions', () => {
    const q = questionFrom(stream, 0)!;
    expect(questionSecondsLeft(q, 0)).toBe(900);
    expect(questionSecondsLeft(q, 899_500)).toBe(1);
    expect(questionSecondsLeft(q, 2_000_000)).toBe(0);
    expect(questionSecondsLeft({ ...q, timeoutSeconds: 0 }, 0)).toBeNull();
    expect(addQuestion(addQuestion([], q), q)).toHaveLength(1);
    expect(formatClock(125)).toBe('2:05');
  });
});

describe('chat stream additions', () => {
  it('keeps live tool arguments and the full finished result', () => {
    const turn: Turn = { key: 'k', role: 'assistant', content: '', tools: [] };
    const frame = (o: object) => ({ type: 'run_frame' as const, frame: { contractVersion: 2, runId: 'r', ...o } as never });
    applyChatEvent(turn, frame({ eventType: 'tool_call_proposed', toolCall: { id: 'c1', name: 'read_file', arguments: { file_path: 'a' } } }));
    expect(turn.tools[0]).toMatchObject({ id: 'c1', status: 'running', arguments: '{"file_path":"a"}' });
    applyChatEvent(
      turn,
      frame({
        eventType: 'tool_call_completed',
        toolCallId: 'c1',
        toolName: 'read_file',
        elapsedMs: 12,
        result: { toolCallId: 'c1', success: true, content: 'text' },
      }),
    );
    expect(turn.tools[0]).toMatchObject({ status: 'ok', elapsedMs: 12, arguments: '{"file_path":"a"}', result: 'text' });
  });
});

describe('saved prompts with mentioned files', () => {
  it('splits the block off and lists the attachments', () => {
    const { splitMentionBlock, turnsFromDetail, historyForRequest } = jest.requireActual('@/lib/transcript') as typeof import('@/lib/transcript');
    const saved =
      'Read @notes.txt please\n\n<mentioned-files>\nThe user attached these.\n<file path="notes.txt" lines="1" view="full">\n     1\thello\n</file>\n<directory path="src" entries="3">\na\n</directory>\n</mentioned-files>';
    const r = splitMentionBlock(saved)!;
    expect(r.text).toBe('Read @notes.txt please');
    expect(r.attachments.attached).toEqual([
      { path: 'notes.txt', kind: 'file', lines: 1 },
      { path: 'src', kind: 'directory', lines: undefined },
    ]);
    expect(splitMentionBlock('plain text')).toBeNull();
    const turns = turnsFromDetail({ messages: [{ role: 'user', content: saved }] } as never);
    expect(turns[0].content).toBe('Read @notes.txt please');
    expect(historyForRequest(turns)[0].content).toBe(saved);
  });
});
