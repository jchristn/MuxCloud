import { View } from 'react-native';
import { useTranslation } from 'react-i18next';
import type { MuxEndpoint } from '@/types/mux';
import { spacing } from '@/theme/palette';
import { Sheet } from '../Sheet';
import { ListRow, T, ToggleRow } from '../ui';

export interface EndpointSheetProps {
  visible: boolean;
  endpoints: MuxEndpoint[];
  endpoint: string;
  planMode: boolean;
  onPlanMode: (on: boolean) => void;
  onPick: (endpoint: MuxEndpoint) => void;
  onEffort: () => void;
  onClose: () => void;
}

/** The endpoint picker, with the plan mode switch and the reasoning effort of the chosen endpoint. */
export function EndpointSheet({ visible, endpoints, endpoint, planMode, onPlanMode, onPick, onEffort, onClose }: EndpointSheetProps) {
  const { t } = useTranslation();
  return (
    <Sheet visible={visible} title={t('mobile.chat.endpoint')} onClose={onClose}>
      {endpoints.length === 0 ? <T variant="muted">{t('mobile.chat.noEndpoint')}</T> : null}
      <View style={{ marginHorizontal: -spacing.lg }}>
        {endpoints.map((e) => (
          <ListRow key={e.name} title={e.name} subtitle={[e.adapterType, e.model].filter(Boolean).join(' · ')} selected={e.name === endpoint} onPress={() => onPick(e)} />
        ))}
      </View>
      <ToggleRow label={t('mobile.chat.planMode')} hint={t('mobile.chat.planModeHint')} value={planMode} onChange={onPlanMode} />
      {endpoint ? (
        <View style={{ marginHorizontal: -spacing.lg }}>
          <ListRow
            title={t('mobile.effort.short')}
            subtitle={t('mobile.effort.' + (endpoints.find((e) => e.name === endpoint)?.reasoningEffort || 'off').toLowerCase())}
            onPress={onEffort}
          />
        </View>
      ) : null}
    </Sheet>
  );
}
