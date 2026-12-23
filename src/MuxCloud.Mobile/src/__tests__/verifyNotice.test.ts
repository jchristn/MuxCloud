import { flattenKeys } from '@dashboard/i18n/catalog';
import { mobileResources } from '@/i18n/mobile';
import { verifyNotice } from '@/lib/verifyNotice';
import type { MuxWsFrame } from '@/types/mux';

/** Run frames shaped like mux 3.1 writes them (AgentEventSerializer: camelCase, `eventType` first). */
const frame = (eventType: string, fields: object) => ({ eventType, contractVersion: 2, runId: 'run_1', ...fields }) as unknown as MuxWsFrame;

describe('verify notices (mux 3.1)', () => {
  it('verify_started names the command and attempt', () => {
    expect(verifyNotice(frame('verify_started', { command: 'npm test', attempt: 2 }))).toEqual({
      key: 'mobile.verify.started',
      values: { command: 'npm test', attempt: 2, exitCode: 0, durationMs: 0 },
      warning: false,
    });
  });

  it.each([
    ['passed', 'mobile.verify.passed', false],
    ['handed_back', 'mobile.verify.handedBack', true],
    ['limit_reached', 'mobile.verify.limitReached', true],
    ['reported', 'mobile.verify.reported', true],
    ['some_future_outcome', 'mobile.verify.reported', true],
  ])('verify_completed with outcome %s uses %s', (outcome, key, warning) => {
    const notice = verifyNotice(frame('verify_completed', { command: 'make', attempt: 1, exitCode: 4, durationMs: 90, outcome, passed: outcome === 'passed' }));
    expect(notice?.key).toBe(key);
    expect(notice?.warning).toBe(warning);
    expect(notice?.values.exitCode).toBe(4);
    expect(notice?.values.durationMs).toBe(90);
  });

  it('bad field types fall back to empty values', () => {
    const notice = verifyNotice(frame('verify_completed', { command: 3, exitCode: 'x' }));
    expect(notice?.values).toEqual({ command: '', attempt: 0, exitCode: 0, durationMs: 0 });
  });

  it('other frames give no notice', () => {
    expect(verifyNotice(frame('assistant_text', { text: 'hi' }))).toBeNull();
    expect(verifyNotice(frame('context_compacted', {}))).toBeNull();
  });

  it.each(Object.keys(mobileResources))('%s has every verify string', (code) => {
    const keys = new Set(flattenKeys(mobileResources[code]));
    for (const k of ['started', 'passed', 'handedBack', 'limitReached', 'reported']) expect([code, keys.has('verify.' + k)]).toEqual([code, true]);
  });
});
