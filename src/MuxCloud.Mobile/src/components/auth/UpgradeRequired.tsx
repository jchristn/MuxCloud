import { Platform, View } from 'react-native';
import Constants from 'expo-constants';
import * as Linking from 'expo-linking';
import { useSafeAreaInsets } from 'react-native-safe-area-context';
import { useTranslation } from 'react-i18next';
import { Button, T } from '@/components/ui';
import { storeUrl } from '@/lib/appStore';
import { useTheme } from '@/theme/ThemeContext';
import { spacing } from '@/theme/palette';

/**
 * Full-screen notice shown instead of the app once Mux Cloud answers `426 ClientUpgradeRequired`: this version of the
 * app is below the server's minimum, so the only way on is the store update.
 */
export function UpgradeRequired({ message }: { message: string | null }) {
  const { t } = useTranslation();
  const p = useTheme();
  const insets = useSafeAreaInsets();
  const url = storeUrl(Platform.OS, Constants.expoConfig?.android?.package);
  return (
    <View
      testID="upgrade-required"
      style={{ flex: 1, backgroundColor: p.bg, justifyContent: 'center', padding: spacing.xl, paddingTop: insets.top + spacing.xl, paddingBottom: insets.bottom + spacing.xl, gap: spacing.lg }}
    >
      <T variant="heading" accessibilityRole="header">
        {t('mobile.upgrade.title')}
      </T>
      <T>{t('mobile.upgrade.body')}</T>
      {message ? <T variant="small">{t('mobile.upgrade.serverSays', { message })}</T> : null}
      <Button testID="open-store" title={t('mobile.upgrade.openStore')} onPress={() => void Linking.openURL(url).catch(() => undefined)} />
    </View>
  );
}
