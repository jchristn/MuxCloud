import { View } from 'react-native';
import { useTranslation } from 'react-i18next';
import { folderName } from '@/lib/sessions';
import type { MuxCheckpointStatus } from '@/types/mux';
import { spacing } from '@/theme/palette';
import { T } from '../ui';
import { HeaderAction } from './HeaderAction';

export interface ConversationHeaderProps {
  title: string;
  machineName: string;
  folder: string | null;
  online: boolean;
  sessionId: string | null;
  checkpoint: MuxCheckpointStatus | null;
  busy: boolean;
  onUndo: () => void;
  onRedo: () => void;
  onStats: () => void;
  onInstructions: () => void;
}

/** The conversation's title, machine and folder, and its Undo, Redo, Stats, and Instructions actions. */
export function ConversationHeader(props: ConversationHeaderProps) {
  const { title, machineName, folder, online, sessionId, checkpoint, busy } = props;
  const { t } = useTranslation();
  return (
    <View style={{ gap: spacing.xs }}>
      <T variant="title">{title}</T>
      <T variant="small" numberOfLines={1}>
        {[machineName, folderName(folder || undefined)].filter(Boolean).join(' · ')}
      </T>
      {online && (sessionId || checkpoint?.isRepository) ? (
        <View style={{ flexDirection: 'row', flexWrap: 'wrap', gap: spacing.sm, marginTop: spacing.xs }}>
          {checkpoint?.isRepository ? (
            <>
              <HeaderAction label={t('mobile.chat.undo')} onPress={props.onUndo} enabled={checkpoint.canUndo && !busy} />
              <HeaderAction label={t('mobile.chat.redo')} onPress={props.onRedo} enabled={checkpoint.canRedo && !busy} />
            </>
          ) : null}
          {sessionId ? <HeaderAction label={t('mobile.stats.title')} onPress={props.onStats} /> : null}
          <HeaderAction label={t('mobile.instructions.short')} onPress={props.onInstructions} />
        </View>
      ) : null}
    </View>
  );
}
