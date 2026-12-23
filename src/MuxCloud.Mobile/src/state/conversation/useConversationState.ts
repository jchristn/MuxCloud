import { useRef, useState } from 'react';
import type { Suggestion } from '@/lib/chatCommands';
import type { SseHandle } from '@/lib/sseTransport';
import type { PendingApproval, Turn } from '@/lib/transcript';
import type { MuxCheckpointStatus, MuxEndpoint, MuxQuestion, MuxRunTask, MuxSessionDetail } from '@/types/mux';

/** The model readiness shown as a dot by the endpoint name. */
export interface ModelState {
  state: 'loading' | 'ready' | 'unreachable';
  error?: string | null;
}

/** The task plan of the run in progress. */
export interface TaskPlan {
  tasks: MuxRunTask[];
  completed: number;
  total: number;
}

/** A plan proposed in plan mode, waiting to be run or refined. */
export interface ProposedPlan {
  text: string;
  executionPrompt: string;
}

/**
 * Every piece of state a conversation screen holds, in one place so the conversation hooks (detail loading, machine
 * context, live events, turns, commands) share it. `sessionId` follows the `sessionId` prop when the screen is reused
 * for another conversation.
 */
export function useConversationState(propSessionId: string | null, initialEndpoint: string | undefined, workingDirectory: string | undefined) {
  const [sessionId, setSessionId] = useState<string | null>(propSessionId);
  const [detail, setDetail] = useState<MuxSessionDetail | null>(null);
  const [turns, setTurns] = useState<Turn[]>([]);
  const [loading, setLoading] = useState(!!propSessionId);
  const [error, setError] = useState<unknown>(null);
  const [input, setInput] = useState('');
  const [busy, setBusy] = useState(false);
  const [runId, setRunId] = useState<string | null>(null);
  const [approvals, setApprovals] = useState<PendingApproval[]>([]);
  // ask_user questions waiting for an answer (this screen's own turn, or a mirrored run); the first one is shown.
  const [questions, setQuestions] = useState<MuxQuestion[]>([]);
  const [questionHidden, setQuestionHidden] = useState(false);
  const [endpoints, setEndpoints] = useState<MuxEndpoint[]>([]);
  const [endpoint, setEndpoint] = useState<string>(initialEndpoint ?? '');
  const [planMode, setPlanMode] = useState(false);
  // Auto-approve applies to this conversation only, and is offered only when the machine lets this caller approve
  // tools (a machine with remote approval off, or an older mux without the capabilities route, hides it).
  const [autoApprove, setAutoApprove] = useState(false);
  const [canAutoApprove, setCanAutoApprove] = useState(false);
  const [plan, setPlan] = useState<ProposedPlan | null>(null);
  const [planFeedback, setPlanFeedback] = useState<string | null>(null);
  const [mirroring, setMirroring] = useState(false);
  const [modelState, setModelState] = useState<ModelState | null>(null);
  const [contextTokens, setContextTokens] = useState<number | null>(null);
  // `/cwd`: a folder for this conversation's next turns (sent as WorkingDirectory).
  const [cwdOverride, setCwdOverride] = useState<string | null>(null);
  const [checkpoint, setCheckpoint] = useState<MuxCheckpointStatus | null>(null);
  const [tasks, setTasks] = useState<TaskPlan | null>(null);
  const [skillNames, setSkillNames] = useState<string[]>([]);
  // Steering messages the run did not take (it finished first): sent as the next prompt once the run ends.
  const [queued, setQueued] = useState<string[]>([]);
  const [fileSuggestions, setFileSuggestions] = useState<Suggestion[]>([]);
  // Sheets.
  const [pickEndpoint, setPickEndpoint] = useState(false);
  const [trustOpen, setTrustOpen] = useState(false);
  const [infoTurn, setInfoTurn] = useState<Turn | null>(null);
  const [statsOpen, setStatsOpen] = useState(false);
  const [effortOpen, setEffortOpen] = useState(false);
  const [historyOpen, setHistoryOpen] = useState(false);
  const [instructionsOpen, setInstructionsOpen] = useState(false);

  const [propSession, setPropSession] = useState(propSessionId);
  if (propSessionId !== propSession) {
    setPropSession(propSessionId);
    setSessionId(propSessionId);
  }

  const folder = cwdOverride || detail?.workingDirectory || workingDirectory || null;

  return {
    sessionId,
    setSessionId,
    detail,
    setDetail,
    turns,
    setTurns,
    loading,
    setLoading,
    error,
    setError,
    input,
    setInput,
    busy,
    setBusy,
    runId,
    setRunId,
    approvals,
    setApprovals,
    questions,
    setQuestions,
    questionHidden,
    setQuestionHidden,
    endpoints,
    setEndpoints,
    endpoint,
    setEndpoint,
    planMode,
    setPlanMode,
    autoApprove,
    setAutoApprove,
    canAutoApprove,
    setCanAutoApprove,
    plan,
    setPlan,
    planFeedback,
    setPlanFeedback,
    mirroring,
    setMirroring,
    modelState,
    setModelState,
    contextTokens,
    setContextTokens,
    cwdOverride,
    setCwdOverride,
    checkpoint,
    setCheckpoint,
    tasks,
    setTasks,
    skillNames,
    setSkillNames,
    queued,
    setQueued,
    fileSuggestions,
    setFileSuggestions,
    pickEndpoint,
    setPickEndpoint,
    trustOpen,
    setTrustOpen,
    infoTurn,
    setInfoTurn,
    statsOpen,
    setStatsOpen,
    effortOpen,
    setEffortOpen,
    historyOpen,
    setHistoryOpen,
    instructionsOpen,
    setInstructionsOpen,
    folder,
  };
}

/** What {@link useConversationState} returns. */
export type ConversationState = ReturnType<typeof useConversationState>;

/**
 * The conversation's mutable handles, kept apart from its state so hooks read them only in callbacks and effects. The
 * names end in `Ref` so the React compiler treats them as refs.
 */
export function useConversationRefs() {
  const streamRef = useRef<SseHandle | null>(null);
  const liveTurnRef = useRef<Turn | null>(null);
  /** Run id of the mirrored run, so a replayed run_started (after a reconnect) resets the live turn instead of adding one. */
  const liveRunIdRef = useRef<string | null>(null);
  /** When this screen's own turn last finished. mux saves streamed runs without their tool calls, so reloading the
   * transcript right after our own turn would drop the tool lines the user just watched. */
  const ownFinishedAtRef = useRef(0);
  /** Set when the user taps Stop, so the end of the run is acknowledged in the transcript. */
  const stopRequestedRef = useRef(false);
  /** When this screen last rewound the conversation for a retry, so its own session_rewound does not reload over it. */
  const ownRewindAtRef = useRef(0);
  return { streamRef, liveTurnRef, liveRunIdRef, ownFinishedAtRef, stopRequestedRef, ownRewindAtRef };
}

/** What {@link useConversationRefs} returns. */
export type ConversationRefs = ReturnType<typeof useConversationRefs>;
