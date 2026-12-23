import { ApiError, relayError } from '@dashboard/api';
import type { Turn } from '@/lib/transcript';
import type { MuxWsFrame } from '@/types/mux';

/** What to do after a `POST /runs/{runId}/steer` (mux 3.1) that did not answer 202. */
export type SteerOutcome =
  /** 409 RunFinished: the turn ended first; run the text as the next prompt. */
  | { kind: 'queue' }
  /** 409 SteeringFull: too many messages are waiting. */
  | { kind: 'full' }
  /** 409 RunNotSteerable, 404 (unknown run, or a mux without the route): the run cannot take messages. */
  | { kind: 'unavailable' }
  /** Anything else: show the error. */
  | { kind: 'error'; error: unknown };

/** The outcome of a steer request that threw. */
export function steerFailure(error: unknown): SteerOutcome {
  const e = relayError(error);
  if (!(e instanceof ApiError)) return { kind: 'error', error };
  const detail = e.detailCode ?? e.code;
  if (e.status === 409 && detail === 'RunFinished') return { kind: 'queue' };
  if (e.status === 409 && detail === 'SteeringFull') return { kind: 'full' };
  if (e.status === 409 || e.status === 404 || e.status === 405) return { kind: 'unavailable' };
  return { kind: 'error', error };
}

/** The text of a `run_steered` frame (the model read a steering message), or null for any other frame. */
export function steeredText(frame: MuxWsFrame): string | null {
  if (frame.eventType !== 'run_steered') return null;
  return typeof frame.text === 'string' ? frame.text : '';
}

/**
 * The texts of a `steering_undelivered` frame (the run ended before the model read them), or null for any other
 * frame. Blank texts are dropped.
 */
export function undeliveredTexts(frame: MuxWsFrame): string[] | null {
  if (frame.eventType !== 'steering_undelivered') return null;
  const list = Array.isArray(frame.messages) ? frame.messages : [];
  return list.map((m) => (m && typeof m.text === 'string' ? m.text.trim() : '')).filter((x) => x.length > 0);
}

/** Queued steering texts as one prompt, separated by blank lines; null when there is nothing to send. */
export function joinQueued(texts: string[]): string | null {
  const parts = texts.map((x) => x.trim()).filter((x) => x.length > 0);
  return parts.length > 0 ? parts.join('\n\n') : null;
}

/**
 * The turns after mux read a steering message mid-run: the reply so far ends (`done`), the message shows as a steering
 * user bubble, and the model's answer to it streams into a new pending reply (`next`) on the same run.
 */
export function splitAtSteer(reply: Turn, text: string, key: () => string): { done: Turn; bubble: Turn; next: Turn } {
  return {
    done: { ...reply, pending: false, tools: [...reply.tools] },
    bubble: { key: key(), role: 'user', content: text, tools: [], origin: 'steering' },
    next: { key: key(), role: 'assistant', content: '', tools: [], pending: true, runId: reply.runId },
  };
}
