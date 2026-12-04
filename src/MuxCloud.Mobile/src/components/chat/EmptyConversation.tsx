import { View } from 'react-native';
import { useTranslation } from 'react-i18next';
import { folderName } from '@/lib/sessions';
import { spacing } from '@/theme/palette';
import { T } from '../ui';

/** The empty state of a conversation with no turns yet. */
export function EmptyConversation({ machineName, workingDirectory }: { machineName: string; workingDirectory?: string }) {
  const { t } = useTranslation();
  return (
    <View style={{ paddingVertical: spacing.xxl, gap: spacing.sm, alignItems: 'center' }}>
      <T variant="title" style={{ textAlign: 'center' }}>
        {t('mobile.chat.emptyTitle')}
      </T>
      <T variant="muted" style={{ textAlign: 'center' }}>
        {t('mobile.chat.emptyBody', { machine: machineName, folder: folderName(workingDirectory) || t('mobile.chat.defaultFolder') })}
      </T>
    </View>
  );
}
