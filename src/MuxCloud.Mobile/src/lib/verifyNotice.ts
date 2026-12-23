import type { MuxWsFrame } from '@/types/mux';

/** The i18n key and values for a verify notice line. */
export interface VerifyNoticeText {
  key: string;
  values: Record<string, string | number>;
  /** True for any failed verify, so the line can read as a warning. */
  warning: boolean;
}

const str = (v: unknown) => (typeof v === 'string' ? v : '');
const num = (v: unknown) => (typeof v === 'number' && Number.isFinite(v) ? v : 0);

const OUTCOME_KEYS: Record<string, string> = {
  passed: 'mobile.verify.passed',
  handed_back: 'mobile.verify.handedBack',
  limit_reached: 'mobile.verify.limitReached',
};

/**
 * The notice for a `verify_started` or `verify_completed` run frame (mux 3.1 and later), or null for any other frame.
 * An unknown outcome reads as `reported`, so a newer mux never breaks the transcript.
 */
export function verifyNotice(frame: MuxWsFrame): VerifyNoticeText | null {
  const o = frame as unknown as Record<string, unknown>;
  const values = { command: str(o.command), attempt: num(o.attempt), exitCode: num(o.exitCode), durationMs: num(o.durationMs) };
  if (o.eventType === 'verify_started') return { key: 'mobile.verify.started', values, warning: false };
  if (o.eventType !== 'verify_completed') return null;
  const outcome = str(o.outcome);
  return { key: OUTCOME_KEYS[outcome] ?? 'mobile.verify.reported', values, warning: outcome !== 'passed' };
}
