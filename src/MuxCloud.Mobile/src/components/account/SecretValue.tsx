import { useState } from 'react';
import { Platform, View } from 'react-native';
import * as Clipboard from 'expo-clipboard';
import { useTranslation } from 'react-i18next';
import { Button, T } from '@/components/ui';
import { useTheme } from '@/theme/ThemeContext';
import { font, radius, spacing } from '@/theme/palette';

/** A value shown once (a secret key, a setup key, recovery codes), selectable, in monospace, with a copy button. */
export function SecretValue({ label, value, testID }: { label: string; value: string; testID?: string }) {
  const { t } = useTranslation();
  const p = useTheme();
  const [copied, setCopied] = useState(false);
  const copy = async () => {
    await Clipboard.setStringAsync(value);
    setCopied(true);
  };
  return (
    <View style={{ gap: spacing.xs }}>
      <T variant="small" style={{ fontWeight: '600', color: p.text }}>
        {label}
      </T>
      <View testID={testID} style={{ backgroundColor: p.codeBg, borderColor: p.line, borderWidth: 1, borderRadius: radius.sm, padding: spacing.md }}>
        <T selectable style={{ fontFamily: Platform.OS === 'ios' ? 'Menlo' : 'monospace', fontSize: font.mono }}>
          {value}
        </T>
      </View>
      <Button compact kind="secondary" title={copied ? t('common.copied') : t('common.copyValue', { label })} onPress={() => void copy()} style={{ alignSelf: 'flex-start' }} />
    </View>
  );
}
