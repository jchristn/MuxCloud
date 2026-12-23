import { useEffect } from 'react';
import { Keyboard } from 'react-native';
import type { TFunction } from 'i18next';
import type { AuthController } from '@/auth/AuthController';
import { addQuestion, questionFrom } from '@/lib/questions';
import { OWN_REWIND_WINDOW_MS, reloadOnRewind } from '@/lib/retry';
import { applyRunFrame, approvalFromFrame, type Turn } from '@/lib/transcript';
import { listAll, type MachineApi } from '@/relay/machineApi';
import { createMachineSocket } from '@/state/accountEvents';
import type { MuxRunTask, MuxSessionDetail } from '@/types/mux';
import { nextKey, noteTurn } from './turns';
import type { ConversationRefs, ConversationState } from './useConversationState';

/**
 * Live updates from the machine's own socket through the relay: runs started on any other surface (mirrored into a
 * live turn), approvals and ask_user questions with their resolutions, task plans, and transcript changes. Also finds a
 * run already in progress when the conversation opens, so Stop can cancel it before any frame names it.
 */
export function useMachineEvents(auth: AuthController, api: MachineApi, machineId: string, online: boolean, s: ConversationState, refs: ConversationRefs, loadDetail: () => Promise<void>, t: TFunction): void {
  const { sessionId } = s;
  const { streamRef, liveTurnRef, liveRunIdRef, ownFinishedAtRef, stopRequestedRef, ownRewindAtRef } = refs;
  const { setRunId, setApprovals, setQuestions, setQuestionHidden, setTasks, setDetail, setTurns, setMirroring } = s;

  useEffect(() => {
    if (!sessionId || !online) return;
    const socket = createMachineSocket(auth, machineId, {
      subscription: { sessionId },
      onFrame: (frame) => {
        // Any frame that names the run (approvals, run_started, run_completed) tells Stop what to cancel.
        if (frame.runId && !streamRef.current && frame.eventType !== 'run_completed') setRunId(frame.runId);
        const approval = approvalFromFrame(frame, Date.now());
        if (approval) {
          Keyboard.dismiss();
          setApprovals((list) => (list.some((a) => a.toolCallId === approval.toolCallId) ? list : [...list, approval]));
          return;
        }
        if (frame.eventType === 'ask_user') {
          const q = questionFrom(frame, Date.now());
          if (q) {
            Keyboard.dismiss();
            setQuestionHidden(false);
            setQuestions((list) => addQuestion(list, q));
          }
          return;
        }
        if (frame.eventType === 'ask_user_resolved') {
          setQuestions((list) => list.filter((q) => q.questionId !== frame.questionId));
          return;
        }
        if (frame.eventType === 'approval_resolved') {
          setApprovals((list) => list.filter((a) => a.toolCallId !== frame.toolCallId));
          return;
        }
        if (frame.eventType === 'task_plan_updated') {
          const list = (frame.tasks ?? []) as MuxRunTask[];
          if (list.length > 0) setTasks({ tasks: list, completed: frame.completedCount ?? 0, total: frame.totalCount ?? list.length });
          return;
        }
        // mux 3.1: the conversation was rewound (a retry on any surface). Reload it, unless this screen's own retry just
        // did and already shows the rewound transcript (its transcript_changed follows and is skipped the same way).
        const ownRewind = Date.now() - ownRewindAtRef.current < OWN_REWIND_WINDOW_MS;
        if (frame.eventType === 'session_rewound') {
          if (reloadOnRewind(!!streamRef.current, ownRewindAtRef.current, Date.now())) void loadDetail();
          return;
        }
        if (frame.eventType === 'transcript_changed') {
          if (ownRewind) return;
          if (!streamRef.current && Date.now() - ownFinishedAtRef.current > 5000) void loadDetail();
          // Right after this screen's own turn, the change is usually the AI-generated title: take just the title.
          else if (!streamRef.current)
            void api.sessions
              .getSession(sessionId)
              .then((d) => setDetail((current) => (current ? { ...current, title: d.title ?? current.title } : (d as unknown as MuxSessionDetail))))
              .catch(() => undefined);
          return;
        }
        // While this screen streams its own turn over SSE, the same run's frames also arrive here: ignore them.
        // Only run_started and run_completed carry a runId, so a mirrored run is tracked from its start.
        if (streamRef.current) return;
        if (frame.eventType === 'run_started') {
          const existing = liveTurnRef.current;
          if (existing && (!frame.runId || frame.runId === liveRunIdRef.current)) {
            // The socket reconnected and mux replays the run from its start: begin the same turn again.
            existing.content = '';
            existing.thinking = undefined;
            existing.tools = [];
            setTurns((list) => list.map((x) => (x.key === existing.key ? { ...existing } : x)));
            return;
          }
          const turn: Turn = { key: nextKey(), role: 'assistant', content: '', tools: [], pending: true };
          liveTurnRef.current = turn;
          liveRunIdRef.current = frame.runId ?? null;
          setMirroring(true);
          setRunId(frame.runId ?? null);
          setTurns((list) => [...list, turn]);
          return;
        }
        if (frame.eventType === 'run_completed' && !liveTurnRef.current) {
          setMirroring(false);
          setRunId(null);
          setApprovals([]);
          void loadDetail();
          return;
        }
        const live = liveTurnRef.current;
        if (!live) return;
        const finished = applyRunFrame(live, frame);
        setTurns((list) => list.map((x) => (x.key === live.key ? { ...live, tools: [...live.tools] } : x)));
        if (!finished) return;
        if (stopRequestedRef.current) {
          stopRequestedRef.current = false;
          setTurns((list) => [...list, noteTurn(t('mobile.chat.stopped'))]);
        }
        liveTurnRef.current = null;
        liveRunIdRef.current = null;
        setMirroring(false);
        setRunId(null);
        setApprovals([]);
        void loadDetail();
      },
    });
    socket.start();
    return () => socket.stop();
  }, [auth, machineId, sessionId, online, loadDetail, t, api, streamRef, liveTurnRef, liveRunIdRef, ownFinishedAtRef, stopRequestedRef, ownRewindAtRef, setRunId, setApprovals, setQuestions, setQuestionHidden, setTasks, setDetail, setTurns, setMirroring]);

  useEffect(() => () => streamRef.current?.abort(), [streamRef]);

  // Opening a conversation whose run is already in progress (from the approvals inbox, a notification, or another
  // device): find that run so Stop can cancel it even before any frame names it.
  useEffect(() => {
    if (!sessionId || !online) return;
    let alive = true;
    void listAll((q) => api.runs.listRuns(q))
      .then((runs) => {
        const active = runs.find((run) => run.sessionId === sessionId && !run.isTerminal);
        if (alive && active && !streamRef.current) {
          setRunId(active.runId);
          setMirroring(true);
        }
      })
      .catch(() => undefined);
    return () => {
      alive = false;
    };
  }, [api, sessionId, online, streamRef, setRunId, setMirroring]);
}
