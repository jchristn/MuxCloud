import { Pressable, View } from 'react-native';
import Ionicons from '@expo/vector-icons/Ionicons';
import { useTranslation } from 'react-i18next';
import { useTheme } from '@/theme/ThemeContext';
import { radius, spacing } from '@/theme/palette';
import { T } from '../ui';

/** A hidden ask_user question still waiting: tapping it opens the question again. */
export function QuestionBanner({ question, onOpen }: { question: string; onOpen: () => void }) {
  const p = useTheme();
  const { t } = useTranslation();
  return (
    <Pressable
      testID="question-banner"
      onPress={onOpen}
      accessibilityRole="button"
      style={{ flexDirection: 'row', alignItems: 'center', gap: spacing.md, borderWidth: 1, borderColor: p.warning, backgroundColor: p.warningSoft, borderRadius: radius.lg, padding: spacing.md }}
    >
      <Ionicons name="help-circle-outline" size={24} color={p.warning} />
      <View style={{ flex: 1 }}>
        <T style={{ fontWeight: '600' }}>{t('mobile.ask.waiting')}</T>
        <T variant="small" numberOfLines={2}>
          {question}
        </T>
      </View>
      <T style={{ color: p.accent, fontWeight: '600' }}>{t('mobile.ask.answer')}</T>
    </Pressable>
  );
}
