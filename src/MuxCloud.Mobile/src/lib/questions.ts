import type { MuxQuestion } from '@/types/mux';

type Obj = Record<string, unknown>;

/**
 * Normalizes an `ask_user` frame (the chat stream event and the run's socket frame are the same camelCase shape).
 * Returns null without the ids an answer needs. mux always allows Other and Skip, so both default to true.
 */
export function questionFrom(data: unknown, now: number): MuxQuestion | null {
  if (!data || typeof data !== 'object') return null;
  const o = data as Obj;
  const runId = typeof o.runId === 'string' ? o.runId : '';
  const questionId = typeof o.questionId === 'string' ? o.questionId : '';
  if (!runId || !questionId) return null;
  const options = (Array.isArray(o.options) ? (o.options as Obj[]) : [])
    .map((x) => ({ label: String(x?.label ?? ''), description: (x?.description as string | undefined) || undefined }))
    .filter((x) => x.label);
  return {
    runId,
    questionId,
    sessionId: (o.sessionId as string | undefined) || undefined,
    question: String(o.question ?? ''),
    options,
    multiSelect: o.multiSelect === true,
    allowOther: o.allowOther !== false,
    allowSkip: o.allowSkip !== false,
    timeoutSeconds: Number(o.timeoutSeconds ?? 0) || 0,
    receivedAt: now,
  };
}

/** Seconds left before an unanswered question times out (and the model picks a default); null without a timeout. */
export function questionSecondsLeft(q: MuxQuestion, now: number): number | null {
  if (!q.timeoutSeconds) return null;
  return Math.max(0, Math.ceil(q.timeoutSeconds - (now - q.receivedAt) / 1000));
}

/** Adds a question to a pending list once (a reconnect replays the same frame). */
export function addQuestion(list: MuxQuestion[], q: MuxQuestion): MuxQuestion[] {
  return list.some((x) => x.questionId === q.questionId) ? list : [...list, q];
}

/** 125 seconds as 2:05. */
export function formatClock(seconds: number): string {
  const s = Math.max(0, Math.floor(seconds));
  return Math.floor(s / 60) + ':' + String(s % 60).padStart(2, '0');
}
