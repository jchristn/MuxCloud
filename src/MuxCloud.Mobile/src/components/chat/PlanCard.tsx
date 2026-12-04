import { View } from 'react-native';
import { useTranslation } from 'react-i18next';
import type { TurnOptions } from '@/state/conversation/useChatTurn';
import type { ProposedPlan } from '@/state/conversation/useConversationState';
import { useTheme } from '@/theme/ThemeContext';
import { radius, spacing } from '@/theme/palette';
import { Button, Field, T } from '../ui';

export interface PlanCardProps {
  plan: ProposedPlan;
  /** Offer "Run with auto-approve" (the machine lets this caller approve tools). */
  canAutoApprove: boolean;
  /** Feedback being written to keep planning, or null when the field is closed. */
  feedback: string | null;
  onFeedbackChange: (feedback: string | null) => void;
  /** Leave plan mode and run the plan, or send feedback and keep planning. */
  onRun: (prompt: string, options: TurnOptions) => void;
}

/** A plan proposed in plan mode: run it (optionally with auto-approve), or send feedback and keep planning. */
export function PlanCard({ plan, canAutoApprove, feedback, onFeedbackChange, onRun }: PlanCardProps) {
  const p = useTheme();
  const { t } = useTranslation();
  return (
    <View testID="plan-card" style={{ gap: spacing.sm, borderColor: p.accent, borderWidth: 1, borderRadius: radius.lg, padding: spacing.lg }}>
      <T variant="title">{t('mobile.chat.planTitle')}</T>
      <T selectable>{plan.text}</T>
      <Button title={t('mobile.chat.runPlan')} onPress={() => onRun(plan.executionPrompt, { planMode: false })} />
      {canAutoApprove ? (
        <Button
          kind="secondary"
          title={t('mobile.chat.runPlanAuto')}
          accessibilityHint={t('mobile.chat.runPlanAutoHint')}
          onPress={() => onRun(plan.executionPrompt, { planMode: false, autoApprove: true })}
        />
      ) : null}
      {feedback === null ? (
        <Button kind="secondary" title={t('mobile.chat.keepPlanning')} onPress={() => onFeedbackChange('')} />
      ) : (
        <View style={{ gap: spacing.sm }}>
          <Field label={t('mobile.chat.planFeedback')} placeholder={t('mobile.chat.planFeedbackHint')} value={feedback} onChangeText={onFeedbackChange} multiline />
          <Button
            title={t('mobile.chat.sendFeedback')}
            disabled={!feedback.trim()}
            onPress={() => {
              const text = feedback.trim();
              onFeedbackChange(null);
              onRun(text, { planMode: true });
            }}
          />
        </View>
      )}
    </View>
  );
}
