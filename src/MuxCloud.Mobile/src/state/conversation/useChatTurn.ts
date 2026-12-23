import { useCallback } from 'react';
import { Keyboard } from 'react-native';
import type { TFunction } from 'i18next';
import { ApiError, relayError } from '@dashboard/api';
import type { AuthController } from '@/auth/AuthController';
import { addQuestion } from '@/lib/questions';
import { splitAtSteer, steeredText, undeliveredTexts } from '@/lib/steering';
import { verifyNotice } from '@/lib/verifyNotice';
import { capStopNotice, routeNotice, spendNotice, spendStatus, unpricedNotice, type RoutingNoticeText, type SpendStatus } from '@/lib/routing';
import { applyChatEvent, historyForRequest, type PendingApproval, type Turn } from '@/lib/transcript';
import { startChatStream, type ChatStreamEvent } from '@/relay/chatStream';
import type { MachineApi } from '@/relay/machineApi';
import type { QuestionAnswer } from '@/components/AskUserSheet';
import type { MuxApprovalDecision, MuxQuestion, MuxRunTask } from '@/types/mux';
import { answerTurn, nextKey, noteTurn } from './turns';
import type { ConversationRefs, ConversationState } from './useConversationState';

/** Options of one turn: plan mode, and an auto-approve override (running a plan with auto-approve). */
export interface TurnOptions {
  planMode: boolean;
  autoApprove?: boolean;
  /** Retry: the rewound conversation to send as history, and the turns to show before the new prompt. */
  replace?: { history: Turn[]; shown: Turn[] };
}

/** What {@link useChatTurn} returns. */
export interface ChatTurn {
  /** Send `text` as the next user turn and stream the reply. */
  runTurn: (text: string, options: TurnOptions) => void;
  /** Cancel the run in progress (this screen's own, or a mirrored one). */
  stop: () => void;
  /** Answer a tool approval. */
  decide: (approval: PendingApproval, decision: MuxApprovalDecision) => void;
  /** Answer an ask_user question; 404 means it was already answered elsewhere or timed out, so it just goes away. */
  answerQuestion: (q: MuxQuestion, a: QuestionAnswer) => Promise<void>;
  /** A local note in the transcript (not sent to the model). */
  note: (content: string) => void;
  /** A local markdown answer in the transcript (command output). */
  answer: (content: string) => void;
}

export interface ChatTurnContext {
  auth: AuthController;
  api: MachineApi;
  machineId: string;
  workingDirectory: string | undefined;
  onSessionCreated?: (sessionId: string) => void;
  refreshCheckpoint: () => void;
  t: TFunction;
}

/**
 * This screen's own turns: streams a reply over SSE through the relay (`POST /v3.0/api/chat`), applying run events to
 * the transcript, and answers the approvals and questions the run raises.
 */
export function useChatTurn(s: ConversationState, refs: ConversationRefs, ctx: ChatTurnContext): ChatTurn {
  const { auth, api, machineId, workingDirectory, onSessionCreated, refreshCheckpoint, t } = ctx;
  const { setTurns, setApprovals, setQuestions, setError } = s;
  const { streamRef, ownFinishedAtRef, stopRequestedRef } = refs;

  const note = useCallback((content: string) => setTurns((list) => [...list, noteTurn(content)]), [setTurns]);
  const answer = useCallback((content: string) => setTurns((list) => [...list, answerTurn(content)]), [setTurns]);

  const decide = useCallback(
    (approval: PendingApproval, decision: MuxApprovalDecision) => {
      setApprovals((list) => list.filter((a) => a.toolCallId !== approval.toolCallId));
      void api.chat.decideRunApproval(approval.runId, approval.toolCallId, { runId: approval.runId, toolCallId: approval.toolCallId, decision }).catch((e) => setError(e));
    },
    [api, setApprovals, setError],
  );

  const answerQuestion = async (q: MuxQuestion, a: QuestionAnswer) => {
    try {
      await api.answerQuestion({ runId: q.runId, questionId: q.questionId }, { answers: a.answers, other: a.other || undefined, skip: a.skip });
      setQuestions((list) => list.filter((x) => x.questionId !== q.questionId));
    } catch (e) {
      setQuestions((list) => list.filter((x) => x.questionId !== q.questionId));
      const failure = relayError(e);
      if (failure instanceof ApiError && failure.status === 404) note(t('mobile.ask.gone'));
      else setError(e);
    }
  };

  const runTurn = (text: string, options: TurnOptions) => {
    const { sessionId, cwdOverride, endpoint, autoApprove, canAutoApprove } = s;
    const user: Turn = { key: nextKey(), role: 'user', content: text, tools: [] };
    // `let`: a steering message mux reads mid-run closes this reply and starts the next one.
    let reply: Turn = { key: nextKey(), role: 'assistant', content: '', tools: [], pending: true };
    const history = historyForRequest(options.replace?.history ?? s.turns);
    const shown = options.replace?.shown;
    setTurns((list) => [...(shown ?? list), user, reply]);
    s.setBusy(true);
    s.setPlan(null);
    s.setPlanFeedback(null);
    s.setTasks(null);
    setError(null);
    let ownRunId: string | null = null;
    // mux 3.1 routing and spend caps: the run's latest spend, and the one spend line this turn keeps up to date.
    let lastSpend: SpendStatus | null = null;
    let capStopped = false;
    let spendKey: string | null = null;
    const addNote = (line: RoutingNoticeText) => setTurns((list) => [...list, noteTurn(t(line.key, line.values), line.warning)]);
    const update = (event: ChatStreamEvent) => {
      if (event.type === 'run_accepted') {
        ownRunId = event.runId;
        reply.runId = event.runId;
        s.setRunId(event.runId);
        if (!sessionId && event.sessionId) {
          s.setSessionId(event.sessionId);
          onSessionCreated?.(event.sessionId);
        }
        return;
      }
      if (event.type === 'approval_requested') {
        Keyboard.dismiss();
        const a = event.approval;
        setApprovals((list) => (list.some((x) => x.toolCallId === a.toolCallId) ? list : [...list, a]));
        return;
      }
      if (event.type === 'plan_proposed') {
        s.setPlan({ text: event.text, executionPrompt: event.executionPrompt });
        return;
      }
      if (event.type === 'ask_user') {
        Keyboard.dismiss();
        s.setQuestionHidden(false);
        setQuestions((list) => addQuestion(list, event.question));
        return;
      }
      if (event.type === 'attachments_resolved') {
        user.attachments = event.attachments;
        setTurns((list) => list.map((x) => (x.key === user.key ? { ...user } : x)));
        return;
      }
      if (event.type === 'context_compacted') {
        const c = event.compaction;
        const notice = noteTurn(
          t('mobile.compact.auto', {
            before: c.messagesBefore,
            after: c.messagesAfter,
            tokensBefore: c.estimatedTokensBefore,
            tokensAfter: c.estimatedTokensAfter,
          }),
        );
        // The notice goes before the reply being streamed, where the compaction happened.
        const at0 = reply.key;
        setTurns((list) => {
          const at = list.findIndex((x) => x.key === at0);
          return at < 0 ? [...list, notice] : [...list.slice(0, at), notice, ...list.slice(at)];
        });
        return;
      }
      if (event.type === 'run_frame') {
        const steered = steeredText(event.frame);
        if (steered !== null) {
          // mux read a steering message: the reply so far ends, the message shows as a user bubble, and the model's
          // answer to it streams into a new reply.
          const { done, bubble, next } = splitAtSteer(reply, steered, nextKey);
          reply = next;
          setTurns((list) => [...list.map((x) => (x.key === done.key ? done : x)), bubble, next]);
          return;
        }
        const undelivered = undeliveredTexts(event.frame);
        if (undelivered !== null) {
          if (undelivered.length > 0) {
            s.setQueued((list) => [...list, ...undelivered]);
            setTurns((list) => [...list, noteTurn(t('mobile.chat.undelivered'))]);
          }
          return;
        }
        const route = routeNotice(event.frame);
        if (route) return addNote(route);
        const spend = spendStatus(event.frame);
        if (spend) {
          lastSpend = spend;
          const unpriced = unpricedNotice(spend);
          if (unpriced) addNote(unpriced);
          if (spend.maxRunUsd === null && spend.maxDailyUsd === null) return;
          const line = spendNotice(spend, t('mobile.routing.capOff'));
          const turn: Turn = { ...noteTurn(t(line.key, line.values)), key: spendKey ?? nextKey() };
          const replace = spendKey !== null;
          spendKey = turn.key;
          setTurns((list) => (replace ? list.map((x) => (x.key === turn.key ? turn : x)) : [...list, turn]));
          return;
        }
        const capStop = capStopNotice(event.frame, lastSpend);
        if (capStop) {
          capStopped = true;
          return addNote(capStop);
        }
        const verify = verifyNotice(event.frame);
        if (verify) {
          const notice = noteTurn(t(verify.key, verify.values));
          setTurns((list) => [...list, notice]);
          return;
        }
      }
      if (event.type === 'turn_completed' && event.reply.id && !sessionId) {
        s.setSessionId(event.reply.id);
        onSessionCreated?.(event.reply.id);
      }
      if (event.type === 'error' && capStopped && event.code === 'spend_cap_reached') {
        // The stream's terminal error repeats the cap stop the note above already explains: end the reply quietly.
        reply.pending = false;
        const ended: Turn = { ...reply, tools: [...reply.tools] };
        setTurns((list) => list.map((x) => (x.key === ended.key ? ended : x)));
        return;
      }
      applyChatEvent(reply, event);
      // Snapshot now: the updater runs later, when `reply` may already be the next one.
      const current: Turn = { ...reply, tools: [...reply.tools] };
      setTurns((list) =>
        event.type === 'run_canceled'
          ? list.filter((x) => x.key !== current.key && x.key !== user.key)
          : list.map((x) => (x.key === current.key ? current : x)),
      );
    };
    const finish = () => {
      streamRef.current = null;
      ownFinishedAtRef.current = Date.now();
      s.setBusy(false);
      s.setRunId(null);
      setApprovals([]);
      setQuestions([]);
      refreshCheckpoint();
      if (ownRunId)
        void api.runs
          .getRun(ownRunId)
          .then((r) => {
            if (r.finalEstimatedTokens) s.setContextTokens(r.finalEstimatedTokens);
            if (r.tasks && r.tasks.length > 0)
              s.setTasks({ tasks: r.tasks as unknown as MuxRunTask[], completed: r.completedTaskCount ?? 0, total: r.totalTaskCount ?? r.tasks.length });
          })
          .catch(() => undefined);
    };
    streamRef.current = startChatStream({
      client: auth.client,
      machineId,
      request: {
        endpoint,
        id: sessionId ?? '',
        workingDirectory: sessionId ? cwdOverride : cwdOverride || workingDirectory || null,
        messages: [...history, { role: 'user', content: text }],
        planMode: options.planMode,
        autoApproveTools: (options.autoApprove ?? autoApprove) && canAutoApprove,
        askUser: true,
      },
      getAccessToken: () => auth.getAccessToken(),
      refresh: () => auth.refresh(),
      onEvent: update,
      onError: (status, code, message) => {
        applyChatEvent(reply, { type: 'error', code, message: t('errors.' + code, { defaultValue: message, status, seconds: 0 }) });
        const failed: Turn = { ...reply };
        setTurns((list) => list.map((x) => (x.key === failed.key ? failed : x)));
        finish();
      },
      onDone: () => {
        reply.pending = false;
        const last: Turn = { ...reply };
        setTurns((list) => list.map((x) => (x.key === last.key ? last : x)));
        finish();
      },
    });
  };

  const stop = () => {
    stopRequestedRef.current = true;
    streamRef.current?.abort();
    if (s.runId) void api.runs.cancelRun(s.runId).catch(() => undefined);
  };

  return { runTurn, stop, decide, answerQuestion, note, answer };
}
