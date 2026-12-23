import { KeyboardAvoidingView } from 'react-native-keyboard-controller';
import { useHeaderHeight } from 'expo-router/react-navigation';
import { useRef } from 'react';
import { Platform, ScrollView, type ScrollViewInstance } from 'react-native';
import { useTranslation } from 'react-i18next';
import { applyMention, mentionAtEnd, slashSuggestions, type Suggestion } from '@/lib/chatCommands';
import { contextPercent } from '@/lib/chatStats';
import { useChatTurn } from '@/state/conversation/useChatTurn';
import { useConversationRefs, useConversationState } from '@/state/conversation/useConversationState';
import { useKeyboardShown } from '@/state/conversation/useKeyboardShown';
import { useMachineContext } from '@/state/conversation/useMachineContext';
import { useMachineEvents } from '@/state/conversation/useMachineEvents';
import { useSessionDetail } from '@/state/conversation/useSessionDetail';
import { useSlashCommands } from '@/state/conversation/useSlashCommands';
import { useSteerRetry } from '@/state/conversation/useSteerRetry';
import { usePrefs } from '@/state/PrefsContext';
import { useAuth } from '@/state/AuthContext';
import { useMachineApi } from '@/state/useMachineApi';
import { useTheme } from '@/theme/ThemeContext';
import { spacing } from '@/theme/palette';
import { ApprovalCard } from './ApprovalCard';
import { AskUserSheet } from './AskUserSheet';
import { EffortSheet, HistorySheet, InstructionsSheet, StatsSheet, TaskPlanCard, TrustSheet, TurnInfoSheet } from './ChatSheets';
import { Composer } from './chat/Composer';
import { ConversationHeader } from './chat/ConversationHeader';
import { EmptyConversation } from './chat/EmptyConversation';
import { EndpointSheet } from './chat/EndpointSheet';
import { PlanCard } from './chat/PlanCard';
import { QuestionBanner } from './chat/QuestionBanner';
import { ConnectionBanner } from './ConnectionBanner';
import { TurnView } from './TurnView';
import { ErrorBox, Loading, Notice } from './ui';

export interface ConversationViewProps {
  machineId: string;
  machineName: string;
  online: boolean;
  /** Existing conversation, or null for a new one. */
  sessionId: string | null;
  /** New conversations: endpoint and working directory chosen on the New conversation screen. */
  initialEndpoint?: string;
  workingDirectory?: string;
  /** The machine assigned an id to a new conversation. */
  onSessionCreated?: (sessionId: string) => void;
  /** Open a management screen (`/usage`, `/endpoints`, and other chat commands). */
  onOpenScreen?: (segment: string) => void;
  /** Start a fresh conversation (`/new`). */
  onNewConversation?: () => void;
}

/**
 * A conversation on a machine, with full parity with the local mux dashboard's chat: transcript, streaming replies
 * over SSE through the relay, thinking and tool calls, tool approvals with the auto-approve countdown, ask_user
 * questions, cancel, plan mode, endpoint switching, chat slash commands and skills, and live mirroring of runs started
 * on any other surface. The state and behavior live in the hooks under `src/state/conversation/`; this view lays out
 * the transcript, the composer (`src/components/chat/`), and the sheets.
 */
export function ConversationView(props: ConversationViewProps) {
  const { machineId, machineName, online, workingDirectory, onSessionCreated, onOpenScreen, onNewConversation } = props;
  const p = useTheme();
  const { t } = useTranslation();
  const { auth } = useAuth();
  const { prefs } = usePrefs();
  const api = useMachineApi(machineId);
  const s = useConversationState(props.sessionId, props.initialEndpoint, workingDirectory);
  const refs = useConversationRefs();
  const scrollRef = useRef<ScrollViewInstance>(null);
  const headerHeight = useHeaderHeight();
  const keyboardShown = useKeyboardShown(scrollRef);
  const loadDetail = useSessionDetail(api, s, refs);
  const refreshCheckpoint = useMachineContext(api, machineId, online, s);
  useMachineEvents(auth, api, machineId, online, s, refs, loadDetail, t);
  const turn = useChatTurn(s, refs, { auth, api, machineId, workingDirectory, onSessionCreated, refreshCheckpoint, t });
  const steering = useSteerRetry(s, refs, turn, { api, online, t });
  const commands = useSlashCommands(s, { api, machineId, turn, retry: steering.retry, loadDetail, onOpenScreen, onNewConversation, t });

  const { sessionId, turns, endpoint, endpoints, questions, plan } = s;
  const contextWindow = endpoints.find((e) => e.name === endpoint)?.contextWindow ?? 0;
  const lastStats = [...turns].reverse().find((x) => x.role === 'assistant' && x.stats)?.stats;
  const usedTokens = s.contextTokens ?? (lastStats ? (lastStats.inputTokens ?? 0) + (lastStats.outputTokens ?? 0) : null);
  const usedPercent = contextPercent(usedTokens, contextWindow);
  const typedMention = mentionAtEnd(s.input);
  const completing = typedMention !== null && s.fileSuggestions.length > 0;
  const suggestions: Suggestion[] = completing ? s.fileSuggestions : slashSuggestions(s.input, { endpoints: endpoints.map((e) => e.name), skills: s.skillNames });
  const pickSuggestion = (sg: Suggestion) => {
    s.setInput((current) => (mentionAtEnd(current) !== null && completing ? applyMention(current, sg.insert) : sg.insert));
    s.setFileSuggestions([]);
  };
  const title = s.detail?.title || (sessionId ? t('conversations.untitled') : t('conversations.newConversation'));
  const runPlan = (prompt: string, options: { planMode: boolean; autoApprove?: boolean }) => {
    s.setPlan(null);
    if (!options.planMode) s.setPlanMode(false);
    turn.runTurn(prompt, options);
  };

  return (
    // keyboard-controller lifts the composer above the keyboard on both platforms (edge-to-edge Android included).
    // This view always sits directly under a stack header (the conversation screen, or the tablet split view's
    // right pane), so the header height is its distance from the top of the screen. automaticOffset measured that
    // distance as 0 on Android, which left the composer under the keyboard.
    <KeyboardAvoidingView style={{ flex: 1, backgroundColor: p.bg }} behavior="padding" keyboardVerticalOffset={headerHeight}>
      <ScrollView
        ref={scrollRef}
        style={{ flex: 1 }}
        contentContainerStyle={{ padding: spacing.lg, gap: spacing.lg }}
        onContentSizeChange={() => scrollRef.current?.scrollToEnd({ animated: true })}
        keyboardShouldPersistTaps="handled"
        keyboardDismissMode={Platform.OS === 'ios' ? 'interactive' : 'on-drag'}
      >
        <ConversationHeader
          title={title}
          machineName={machineName}
          folder={s.folder}
          online={online}
          sessionId={sessionId}
          checkpoint={s.checkpoint}
          busy={s.busy}
          onUndo={() => void commands.runCommand('undo', '', '/undo')}
          onRedo={() => void commands.runCommand('redo', '', '/redo')}
          onStats={() => s.setStatsOpen(true)}
          onInstructions={() => s.setInstructionsOpen(true)}
        />
        <ConnectionBanner />
        {!online ? <Notice tone="warning" text={t('machineDetail.offlineTitle', { name: machineName })} /> : null}
        {s.mirroring ? <Notice text={t('mobile.chat.mirroring')} /> : null}
        {s.loading ? <Loading /> : null}
        {!s.loading && turns.length === 0 ? <EmptyConversation machineName={machineName} workingDirectory={workingDirectory} /> : null}
        {turns.map((x) => (
          <TurnView
            key={x.key}
            turn={x}
            expandThinking={prefs.expandThinking}
            onInfo={s.setInfoTurn}
            onCommand={(command) => s.setInput(command)}
            onRetry={x.key === steering.retryKey ? () => void steering.retry() : undefined}
          />
        ))}
        {s.tasks ? <TaskPlanCard tasks={s.tasks.tasks} completed={s.tasks.completed} total={s.tasks.total} /> : null}
        {s.approvals.map((a) => (
          <ApprovalCard key={a.toolCallId} approval={a} onDecide={(d) => turn.decide(a, d)} />
        ))}
        {questions.length > 0 && s.questionHidden ? <QuestionBanner question={questions[0].question} onOpen={() => s.setQuestionHidden(false)} /> : null}
        {plan ? <PlanCard plan={plan} canAutoApprove={s.canAutoApprove} feedback={s.planFeedback} onFeedbackChange={s.setPlanFeedback} onRun={runPlan} /> : null}
        {s.error ? <ErrorBox error={s.error} onRetry={() => void loadDetail()} /> : null}
      </ScrollView>
      <Composer
        online={online}
        input={s.input}
        onInput={s.setInput}
        suggestions={suggestions}
        onSuggestion={pickSuggestion}
        endpoint={endpoint}
        modelState={s.modelState}
        usedPercent={usedPercent}
        planMode={s.planMode}
        onPlanMode={s.setPlanMode}
        canAutoApprove={s.canAutoApprove}
        autoApprove={s.autoApprove}
        onAutoApprove={s.setAutoApprove}
        keyboardShown={keyboardShown}
        running={s.busy || s.mirroring}
        onPickEndpoint={() => s.setPickEndpoint(true)}
        onHistory={() => s.setHistoryOpen(true)}
        onSend={() => void commands.send()}
        onStop={turn.stop}
        onSteer={steering.canSteer ? () => void steering.steer(s.input) : undefined}
      />
      <EndpointSheet
        visible={s.pickEndpoint}
        endpoints={endpoints}
        endpoint={endpoint}
        planMode={s.planMode}
        onPlanMode={s.setPlanMode}
        onPick={(e) => void commands.switchEndpoint(e)}
        onEffort={() => {
          s.setPickEndpoint(false);
          setTimeout(() => s.setEffortOpen(true), 400);
        }}
        onClose={() => s.setPickEndpoint(false)}
      />
      <TurnInfoSheet api={api} turn={s.infoTurn} contextWindow={contextWindow} onClose={() => s.setInfoTurn(null)} />
      <StatsSheet
        api={api}
        sessionId={sessionId}
        turns={turns}
        contextWindow={contextWindow}
        estimatedTokens={usedTokens}
        visible={s.statsOpen}
        onClose={() => s.setStatsOpen(false)}
      />
      <EffortSheet
        api={api}
        endpoint={endpoint}
        visible={s.effortOpen}
        onClose={() => s.setEffortOpen(false)}
        onSaved={(level) => {
          s.setEffortOpen(false);
          turn.note(t('mobile.chat.effortSet', { endpoint, level: t('mobile.effort.' + level) }));
        }}
      />
      <HistorySheet
        machineId={machineId}
        visible={s.historyOpen}
        onClose={() => s.setHistoryOpen(false)}
        onPick={(prompt) => {
          s.setHistoryOpen(false);
          s.setInput(prompt);
        }}
      />
      <InstructionsSheet api={api} workingDirectory={s.folder} visible={s.instructionsOpen} onClose={() => s.setInstructionsOpen(false)} />
      <AskUserSheet question={questions[0] ?? null} visible={questions.length > 0 && !s.questionHidden} onClose={() => s.setQuestionHidden(true)} onAnswer={turn.answerQuestion} />
      <TrustSheet api={api} workingDirectory={s.folder} visible={s.trustOpen} onClose={() => s.setTrustOpen(false)} onSaved={(message) => turn.note(message)} />
    </KeyboardAvoidingView>
  );
}
