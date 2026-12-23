import { useEffect } from 'react';
import type { TFunction } from 'i18next';
import { retryFailureKey, retryNoticeKey, turnsAfterRetry } from '@/lib/retry';
import { joinQueued, steerFailure } from '@/lib/steering';
import { retryTurnKey } from '@/lib/transcript';
import type { MachineApi } from '@/relay/machineApi';
import type { MuxChatMessage } from '@/types/mux';
import { noteTurn } from './turns';
import type { ChatTurn } from './useChatTurn';
import type { ConversationRefs, ConversationState } from './useConversationState';

/** What {@link useSteerRetry} returns. */
export interface SteerRetry {
  /** Send `text` into this screen's running turn (mux 3.1 steering). */
  steer: (text: string) => Promise<void>;
  /** Rewind the conversation to before its last prompt and run it again (or `prompt` instead). */
  retry: (prompt?: string) => Promise<void>;
  /** True when Send now applies: this screen's own run is busy (never a mirrored run, which this screen did not start). */
  canSteer: boolean;
  /** The key of the user turn Retry applies to, or null when Retry is not offered now. */
  retryKey: string | null;
}

/**
 * Steering and retry (mux 3.1). Send now posts to `POST /runs/{runId}/steer`; a run that finished first queues the text,
 * and queued texts (also those the run returned in `steering_undelivered`) go out as the next prompt when the run ends.
 * Retry calls `POST /sessions/{id}/retry`, shows the rewound conversation and whether files were restored, and streams
 * the prompt again.
 */
export function useSteerRetry(s: ConversationState, refs: ConversationRefs, turn: ChatTurn, ctx: { api: MachineApi; online: boolean; t: TFunction }): SteerRetry {
  const { api, online, t } = ctx;
  const { note, runTurn } = turn;
  const { ownRewindAtRef } = refs;

  // Queued steering goes out as soon as this screen is idle again.
  useEffect(() => {
    if (s.busy || s.mirroring || s.queued.length === 0) return;
    const text = joinQueued(s.queued);
    s.setQueued([]);
    if (text) runTurn(text, { planMode: s.planMode });
  }, [s, runTurn]);

  const steer = async (text: string) => {
    const runId = s.runId;
    const message = text.trim();
    if (!message) return;
    s.setInput('');
    if (!runId) {
      s.setQueued((list) => [...list, message]);
      return;
    }
    try {
      await api.chat.steerRun(runId, { text: message });
      note(t('mobile.chat.steerSent'));
    } catch (e) {
      const outcome = steerFailure(e);
      if (outcome.kind === 'queue') {
        s.setQueued((list) => [...list, message]);
        note(t('mobile.chat.steerQueued'));
        return;
      }
      // Keep the text so it can be sent later.
      s.setInput(message);
      if (outcome.kind === 'full') note(t('mobile.chat.steerFull'));
      else if (outcome.kind === 'unavailable') note(t('mobile.chat.steerUnavailable'));
      else s.setError(outcome.error);
    }
  };

  const retry = async (prompt?: string) => {
    const { sessionId } = s;
    if (s.busy || s.mirroring) return note(t('mobile.chat.retryBusy'));
    if (!sessionId || !retryTurnKey(s.turns)) return note(t('mobile.chat.retryNothing'));
    ownRewindAtRef.current = Date.now();
    try {
      const r = await api.sessions.retrySession(sessionId, prompt ? { prompt } : {});
      const turns = turnsAfterRetry(s.detail, r.messages as unknown as MuxChatMessage[]);
      const key = retryNoticeKey(r);
      runTurn(r.prompt, { planMode: s.planMode, replace: { history: turns, shown: key ? [...turns, noteTurn(t(key))] : turns } });
    } catch (e) {
      const key = retryFailureKey(e);
      if (key) note(t(key));
      else s.setError(e);
    }
  };

  const idle = !s.busy && !s.mirroring && online && !!s.sessionId;
  return { steer, retry, canSteer: s.busy && !s.mirroring && online, retryKey: idle ? retryTurnKey(s.turns) : null };
}
