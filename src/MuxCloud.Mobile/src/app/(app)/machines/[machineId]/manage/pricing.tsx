import { useState } from 'react';
import { RefreshControl, View } from 'react-native';
import { Stack, useLocalSearchParams } from 'expo-router';
import { useTranslation } from 'react-i18next';
import { PricingSourceCard } from '@/components/PricingSourceCard';
import { Badge, Button, Card, Empty, ErrorBox, Field, Loading, Notice, Screen, T } from '@/components/ui';
import { listAll } from '@/relay/machineApi';
import { useAsync } from '@/state/useAsync';
import { useMachineApi } from '@/state/useMachineApi';
import { canDeletePricing, originKey, pricingRows, pricingWrites, type PricingRow as Row } from '@/lib/pricing';
import { spacing } from '@/theme/palette';

/**
 * Model pricing (USD per million tokens), used for the cost figures in usage analytics. On mux 3.1 the table is the
 * effective one: each row says where its price comes from, and only prices stored in pricing.json can be deleted.
 */
export default function Pricing() {
  const { machineId } = useLocalSearchParams<{ machineId: string }>();
  const { t } = useTranslation();
  const api = useMachineApi(machineId);
  const table = useAsync(() => listAll((q) => api.usage.listModelPricing(q)), [api]);
  const [rows, setRows] = useState<Row[]>([]);
  const [busy, setBusy] = useState(false);
  const [error, setError] = useState<unknown>(null);
  const [saved, setSaved] = useState(false);

  // Rebuild the editable rows whenever a new table arrives (adjusted during render, not in an effect).
  const [seenTable, setSeenTable] = useState(table.data);
  if (table.data !== seenTable) {
    setSeenTable(table.data);
    if (table.data) {
      setRows(pricingRows(table.data));
    }
  }

  /** Saves only what changed, one model at a time (`PUT` or `DELETE /pricing/models/{modelId}`). */
  const save = async () => {
    setBusy(true);
    setError(null);
    setSaved(false);
    try {
      for (const w of pricingWrites(table.data ?? [], rows)) {
        if (w.kind === 'set') await api.usage.setModelPricing(w.modelId, w.prices);
        else await api.usage.deleteModelPricing(w.modelId);
      }
      await table.reload();
      setSaved(true);
    } catch (e) {
      setError(e);
    } finally {
      setBusy(false);
    }
  };

  const set = (index: number, patch: Partial<Row>) => setRows((list) => list.map((r, i) => (i === index ? { ...r, ...patch } : r)));

  return (
    <Screen refreshControl={<RefreshControl refreshing={table.loading && !!table.data} onRefresh={() => void table.reload()} />}>
      <Stack.Screen options={{ title: t('mobile.manage.pricing') }} />
      <T variant="muted">{t('mobile.manage.pricingIntro')}</T>
      <PricingSourceCard api={api} onChanged={() => void table.reload()} />
      {table.loading && !table.data ? <Loading /> : null}
      {table.error ? <ErrorBox error={table.error} onRetry={() => void table.reload()} /> : null}
      {table.data && rows.length === 0 ? <Empty title={t('mobile.pricing.none')} body={t('mobile.pricing.noneBody')} /> : null}
      {rows.map((r, i) => (
        <Card key={i}>
          {originKey(r.origin) ? (
            <View style={{ flexDirection: 'row', gap: spacing.sm, alignItems: 'center', flexWrap: 'wrap' }}>
              <Badge label={t(originKey(r.origin) as string)} tone={r.origin === 'provider' ? 'info' : 'neutral'} />
              {r.upstream && r.upstream !== r.model ? <T variant="small">{t('mobile.pricing.upstream', { name: r.upstream })}</T> : null}
            </View>
          ) : null}
          <Field label={t('mobile.pricing.model')} value={r.model} onChangeText={(model) => set(i, { model })} autoCapitalize="none" editable={canDeletePricing(r)} />
          <View style={{ flexDirection: 'row', gap: spacing.sm }}>
            <View style={{ flex: 1 }}>
              <Field label={t('mobile.pricing.input')} value={r.input} keyboardType="decimal-pad" onChangeText={(input) => set(i, { input })} />
            </View>
            <View style={{ flex: 1 }}>
              <Field label={t('mobile.pricing.cached')} value={r.cached} keyboardType="decimal-pad" onChangeText={(cached) => set(i, { cached })} />
            </View>
            <View style={{ flex: 1 }}>
              <Field label={t('mobile.pricing.output')} value={r.output} keyboardType="decimal-pad" onChangeText={(output) => set(i, { output })} />
            </View>
          </View>
          {canDeletePricing(r) ? (
            <Button title={t('common.delete')} kind="ghost" compact onPress={() => setRows((list) => list.filter((_, j) => j !== i))} />
          ) : (
            <T variant="small">{t('mobile.pricing.noDelete', { origin: t(originKey(r.origin) ?? 'mobile.pricing.origin.default') })}</T>
          )}
        </Card>
      ))}
      <Button title={t('mobile.pricing.add')} kind="secondary" onPress={() => setRows((list) => [...list, { model: '', input: '0', cached: '0', output: '0' }])} />
      {error ? <ErrorBox error={error} /> : null}
      {saved ? <Notice tone="success" text={t('mobile.manage.saved')} /> : null}
      <Button title={busy ? t('common.saving') : t('common.save')} busy={busy} onPress={() => void save()} disabled={!table.data} />
    </Screen>
  );
}
