import { View } from 'react-native';
import { useTranslation } from 'react-i18next';
import type { Machine } from '@dashboard/types';
import { needsMuxUpdate } from '@/lib/machineVersion';
import { Notice } from './ui';

/**
 * The D9 update notice (ENDPOINT_SYNC_PLAN.md): this app needs mux 3.0 on the machine. Renders nothing for a machine
 * on 3.0 or later.
 */
export function MachineUpdateNotice({ machine }: { machine: Pick<Machine, 'muxVersion' | 'protocolVersion'> }) {
  const { t } = useTranslation();
  if (!needsMuxUpdate(machine)) return null;
  return (
    <View testID="machine-update-notice" accessibilityLabel={t('mobile.upgrade.machineTitle')}>
      <Notice tone="warning" text={machine.muxVersion ? t('mobile.upgrade.machineBody', { version: machine.muxVersion }) : t('mobile.upgrade.machineBodyNoVersion')} />
    </View>
  );
}
