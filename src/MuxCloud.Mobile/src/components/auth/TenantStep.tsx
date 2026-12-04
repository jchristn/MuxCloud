import { useState } from 'react';
import { View } from 'react-native';
import { useTranslation } from 'react-i18next';
import { labelKey } from '@dashboard/lib';
import type { TenantSummary } from '@dashboard/types';
import { Button, ErrorBox, ListRow } from '@/components/ui';
import { spacing } from '@/theme/palette';

/** Sign-in step for a user in several tenants: pick the one this session works in. */
export function TenantStep({ tenants, onSelect, onCancel }: { tenants: TenantSummary[]; onSelect: (tenantId: string) => Promise<void>; onCancel: () => void }) {
  const { t } = useTranslation();
  const [busy, setBusy] = useState<string | null>(null);
  const [error, setError] = useState<unknown>(null);

  const pick = async (tenantId: string) => {
    setBusy(tenantId);
    setError(null);
    try {
      await onSelect(tenantId);
    } catch (e) {
      setError(e);
    } finally {
      setBusy(null);
    }
  };

  return (
    <>
      {error ? <ErrorBox error={error} /> : null}
      <View style={{ marginHorizontal: -spacing.lg }} accessibilityLabel={t('signin.tenantList')}>
        {tenants.map((tenant) => {
          const role = labelKey('role', tenant.role);
          return (
            <ListRow
              key={tenant.tenantId}
              title={tenant.isPersonal ? t('tenant.personal') : tenant.name}
              subtitle={role ? t(role) : tenant.role}
              onPress={busy ? undefined : () => void pick(tenant.tenantId)}
            />
          );
        })}
      </View>
      <Button title={t('signin.startOver')} kind="ghost" disabled={busy !== null} onPress={onCancel} />
    </>
  );
}
