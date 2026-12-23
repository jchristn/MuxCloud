import { Alert, I18nManager, Keyboard, Pressable, ScrollView, TextInput, View } from 'react-native';
import Ionicons from '@expo/vector-icons/Ionicons';
import { useTranslation } from 'react-i18next';
import type { Suggestion } from '@/lib/chatCommands';
import type { ModelState } from '@/state/conversation/useConversationState';
import { useTheme } from '@/theme/ThemeContext';
import { font, radius, spacing } from '@/theme/palette';
import { Button, T } from '../ui';

export interface ComposerProps {
  online: boolean;
  input: string;
  onInput: (text: string) => void;
  suggestions: Suggestion[];
  onSuggestion: (suggestion: Suggestion) => void;
  endpoint: string;
  modelState: ModelState | null;
  /** Context window use of the conversation, 0 to 100, or null when unknown. */
  usedPercent: number | null;
  planMode: boolean;
  onPlanMode: (on: boolean) => void;
  /** Offer the auto-approve switch (the machine lets this caller approve tools). */
  canAutoApprove: boolean;
  autoApprove: boolean;
  onAutoApprove: (on: boolean) => void;
  keyboardShown: boolean;
  /** A run is in progress (this screen's own, or mirrored): Stop replaces Send. */
  running: boolean;
  onPickEndpoint: () => void;
  onHistory: () => void;
  onSend: () => void;
  onStop: () => void;
  /** Send the typed text into the running turn (mux 3.1 steering); undefined hides Send now (mirrored runs). */
  onSteer?: () => void;
}

/** A pill switch in the composer's option row (plan mode, auto-approve). */
function OptionPill(props: { label: string; on: boolean; tone: 'accent' | 'warning'; onPress: () => void; hint: string; testID?: string; accessibilityLabel?: string }) {
  const p = useTheme();
  const color = props.tone === 'accent' ? p.accent : p.warning;
  const soft = props.tone === 'accent' ? p.accentSoft : p.warningSoft;
  return (
    <Pressable
      testID={props.testID}
      onPress={props.onPress}
      accessibilityRole="switch"
      accessibilityState={{ checked: props.on }}
      accessibilityLabel={props.accessibilityLabel}
      accessibilityHint={props.hint}
      hitSlop={{ top: 6, bottom: 6, left: 4, right: 4 }}
      style={{
        minHeight: 32,
        paddingHorizontal: spacing.md,
        justifyContent: 'center',
        borderRadius: radius.pill,
        borderWidth: 1,
        borderColor: props.on ? color : p.line,
        backgroundColor: props.on ? soft : 'transparent',
      }}
    >
      <T variant="small" style={{ color: props.on ? color : p.muted, fontWeight: '600' }}>
        {props.label}
      </T>
    </Pressable>
  );
}

/**
 * The composer under the transcript: model reachability, slash and `@path` suggestions, the endpoint and context use,
 * plan mode and auto-approve, prompt history, and the prompt with Send or Stop. The tab bar below already sits on the
 * home indicator, so the composer adds no bottom inset of its own.
 */
export function Composer(props: ComposerProps) {
  const p = useTheme();
  const { t } = useTranslation();
  const { modelState, usedPercent, endpoint } = props;
  const modelColor = modelState?.state === 'ready' ? p.success : modelState?.state === 'unreachable' ? p.danger : p.warning;
  const showUnreachable = () => {
    if (modelState?.state === 'unreachable') Alert.alert(t('mobile.chat.modelUnreachable'), modelState.error || '');
  };
  return (
    <View style={{ borderTopColor: p.line, borderTopWidth: 1, backgroundColor: p.panel, paddingHorizontal: spacing.lg, paddingVertical: spacing.sm, gap: spacing.xs }}>
      {modelState?.state === 'unreachable' ? (
        <Pressable onPress={showUnreachable} accessibilityRole="button">
          <T variant="small" numberOfLines={2} style={{ color: p.danger }}>
            {t('mobile.chat.modelUnreachable') + (modelState.error ? ': ' + modelState.error : '')}
          </T>
        </Pressable>
      ) : null}
      {props.suggestions.length > 0 ? (
        <ScrollView horizontal keyboardShouldPersistTaps="always" showsHorizontalScrollIndicator={false} contentContainerStyle={{ gap: spacing.xs }}>
          {props.suggestions.map((sg) => (
            <Pressable
              key={sg.label}
              onPress={() => props.onSuggestion(sg)}
              accessibilityRole="button"
              style={{ minHeight: 32, paddingHorizontal: spacing.md, justifyContent: 'center', borderRadius: radius.pill, backgroundColor: p.panelAlt, borderWidth: 1, borderColor: p.line }}
            >
              <T variant="mono" style={{ color: p.text }} numberOfLines={1}>
                {sg.label}
              </T>
            </Pressable>
          ))}
        </ScrollView>
      ) : null}
      <View style={{ flexDirection: 'row', alignItems: 'center', gap: spacing.sm }}>
        <Pressable
          testID="endpoint-picker"
          onPress={props.onPickEndpoint}
          onLongPress={showUnreachable}
          accessibilityRole="button"
          accessibilityLabel={
            t('mobile.chat.endpoint') +
            (modelState ? ', ' + t('mobile.chat.model.' + modelState.state) : '') +
            (usedPercent !== null ? ', ' + t('mobile.chat.contextUsed', { percent: usedPercent }) : '')
          }
          style={{ flex: 1, minHeight: 32, flexDirection: 'row', alignItems: 'center', gap: spacing.xs }}
        >
          {endpoint && modelState ? <View style={{ width: 8, height: 8, borderRadius: 4, backgroundColor: modelColor }} /> : null}
          <T variant="small" numberOfLines={1} style={{ color: p.accent, flexShrink: 1 }}>
            {t('mobile.chat.endpointValue', { endpoint: endpoint || t('mobile.chat.noEndpointShort') })}
          </T>
          {usedPercent !== null ? (
            <T variant="small" style={{ color: usedPercent >= 90 ? p.danger : usedPercent >= 75 ? p.warning : p.muted, fontVariant: ['tabular-nums'] }}>
              {t('mobile.chat.contextShort', { percent: usedPercent })}
            </T>
          ) : null}
        </Pressable>
        <OptionPill testID="plan-mode" label={t('mobile.chat.planMode')} hint={t('mobile.chat.planModeHint')} on={props.planMode} tone="accent" onPress={() => props.onPlanMode(!props.planMode)} />
        {props.canAutoApprove ? (
          <OptionPill
            testID="auto-approve"
            label={t('mobile.chat.autoApprove')}
            accessibilityLabel={t('mobile.chat.autoApprove')}
            hint={t('mobile.chat.autoApproveHint')}
            on={props.autoApprove}
            tone="warning"
            onPress={() => props.onAutoApprove(!props.autoApprove)}
          />
        ) : null}
      </View>
      <View style={{ flexDirection: 'row', alignItems: 'flex-end', gap: spacing.sm }}>
        <Pressable
          testID="history"
          onPress={props.onHistory}
          accessibilityRole="button"
          accessibilityLabel={t('mobile.history.title')}
          hitSlop={6}
          style={{ width: 36, height: 44, alignItems: 'center', justifyContent: 'center' }}
        >
          <Ionicons name="time-outline" size={22} color={p.muted} />
        </Pressable>
        <TextInput
          testID="composer"
          value={props.input}
          onChangeText={props.onInput}
          placeholder={props.online ? t('mobile.chat.placeholder') : t('errors.MachineOffline')}
          placeholderTextColor={p.muted}
          editable={props.online}
          multiline
          accessibilityLabel={t('mobile.chat.placeholder')}
          style={{
            flex: 1,
            minHeight: 44,
            maxHeight: 160,
            borderColor: p.line,
            borderWidth: 1,
            borderRadius: radius.md,
            paddingHorizontal: spacing.md,
            paddingVertical: spacing.sm,
            color: p.text,
            backgroundColor: p.bg,
            fontSize: font.body,
            textAlign: I18nManager.isRTL ? 'right' : 'left',
          }}
        />
        {props.keyboardShown ? (
          <Pressable
            testID="hide-keyboard"
            onPress={() => Keyboard.dismiss()}
            accessibilityRole="button"
            accessibilityLabel={t('mobile.chat.hideKeyboard')}
            hitSlop={6}
            style={{ width: 44, height: 44, borderRadius: radius.md, borderWidth: 1, borderColor: p.line, alignItems: 'center', justifyContent: 'center' }}
          >
            <Ionicons name="chevron-down" size={22} color={p.muted} />
          </Pressable>
        ) : null}
        {props.running && props.onSteer && props.input.trim() ? (
          <Button testID="steer" title={t('mobile.chat.steerNow')} accessibilityHint={t('mobile.chat.steerHint')} onPress={props.onSteer} disabled={!props.online} />
        ) : null}
        {props.running ? (
          <Button testID="stop" title={t('mobile.chat.stop')} kind="danger" onPress={props.onStop} />
        ) : (
          <Button testID="send" title={t('mobile.chat.send')} onPress={props.onSend} disabled={!props.online || !props.input.trim()} />
        )}
      </View>
    </View>
  );
}
