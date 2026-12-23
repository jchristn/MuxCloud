import { useState } from 'react';
import { View } from 'react-native';
import { useTranslation } from 'react-i18next';
import type { PricingRefreshResult } from '@mux/sdk/rest';
import { formatDateTime } from '@dashboard/lib';
import { listAll, type MachineApi } from '@/relay/machineApi';
import { isMissingRoute } from '@/lib/routeSupport';
import { sourceNotices, type PricingSourceView } from '@/lib/pricing';
import { useAsync } from '@/state/useAsync';
import { spacing } from '@/theme/palette';
import { Sheet } from './Sheet';
import { Badge, Button, Card, ErrorBox, ListRow, Notice, T } from './ui';

/**
 * The price source of a mux 3.1 machine: which provider prices the models, when it last refreshed, whether the prices
 * are stale or the last refresh failed, a picker for another source, and Refresh. Shows nothing on an older mux,
 * where `pricing.json` is the only source. `onChanged` reloads the price table after a refresh or a new source.
 */
export function PricingSourceCard({ api, onChanged }: { api: MachineApi; onChanged: () => void }) {
  const { t, i18n } = useTranslation();
  const status = useAsync(() => api.usage.getPricingSource() as Promise<PricingSourceView>, [api]);
  const [picking, setPicking] = useState(false);
  const providers = useAsync(() => (picking ? listAll((q) => api.usage.listPricingProviders(q)) : Promise.resolve(null)), [api, picking]);
  const [busy, setBusy] = useState(false);
  const [error, setError] = useState<unknown>(null);
  const [result, setResult] = useState<{ tone: 'success' | 'danger'; text: string } | null>(null);

  if (isMissingRoute(status.error)) return null;
  const s = status.data;

  /** Runs a refresh or a source change, then reloads the status and the price table. */
  const run = async (action: () => Promise<PricingRefreshResult | unknown>, isRefresh: boolean) => {
    setBusy(true);
    setError(null);
    setResult(null);
    try {
      const r = await action();
      if (isRefresh) setResult(refreshMessage(r as PricingRefreshResult));
      await status.reload();
      onChanged();
    } catch (e) {
      setError(e);
    } finally {
      setBusy(false);
    }
  };

  const refreshMessage = (r: PricingRefreshResult): { tone: 'success' | 'danger'; text: string } =>
    r.success || r.skipped
      ? { tone: 'success', text: t('mobile.pricing.refreshed', { count: r.modelCount }) }
      : { tone: 'danger', text: t('mobile.pricing.refreshFailed', { message: r.message || r.errorCode || '' }) };

  return (
    <Card>
      <T variant="small" style={{ fontWeight: '600' }}>
        {t('mobile.pricing.source')}
      </T>
      {status.error ? <ErrorBox error={status.error} onRetry={() => void status.reload()} /> : null}
      {s ? (
        <>
          <View style={{ flexDirection: 'row', alignItems: 'center', gap: spacing.sm, flexWrap: 'wrap' }}>
            <T variant="title">{s.displayName || s.source}</T>
            <Badge label={s.remote ? t('mobile.pricing.sourceRemote') : t('mobile.pricing.sourceLocal')} tone="info" />
          </View>
          <T variant="small">{s.fetchedUtc ? t('mobile.pricing.lastRefresh', { time: formatDateTime(i18n.language, s.fetchedUtc) }) : t('mobile.pricing.neverRefreshed')}</T>
          <T variant="small">{t('mobile.pricing.counts', { models: s.modelCount, provider: s.providerModelCount, overrides: s.overrideCount })}</T>
          {sourceNotices(s).map((n) => (
            <Notice key={n.key} tone={n.tone} text={t(n.key, n.values ?? {})} />
          ))}
        </>
      ) : null}
      {result ? <Notice tone={result.tone} text={result.text} /> : null}
      {error ? <ErrorBox error={error} /> : null}
      <View style={{ flexDirection: 'row', gap: spacing.sm, flexWrap: 'wrap' }}>
        <Button
          testID="pricing-refresh"
          title={busy || s?.refreshing ? t('mobile.pricing.refreshing') : t('mobile.pricing.refresh')}
          kind="secondary"
          compact
          busy={busy}
          disabled={!s || !s.remote}
          onPress={() => void run(() => api.usage.refreshPricing(), true)}
        />
        <Button testID="pricing-source" title={t('mobile.pricing.pickSource')} kind="ghost" compact disabled={!s} onPress={() => setPicking(true)} />
      </View>
      <Sheet visible={picking} title={t('mobile.pricing.pickSource')} onClose={() => setPicking(false)}>
        {providers.error ? <ErrorBox error={providers.error} /> : null}
        <View style={{ marginHorizontal: -spacing.lg }}>
          {(providers.data ?? []).map((p) => (
            <ListRow
              key={p.name}
              title={p.displayName || p.name}
              subtitle={p.description}
              selected={p.name === s?.source}
              trailing={p.name === s?.source ? <Badge label={t('mobile.pricing.active')} tone="success" /> : null}
              onPress={() => {
                setPicking(false);
                if (p.name !== s?.source) void run(() => api.usage.setPricingSource({ source: p.name, refresh: p.remote }), false);
              }}
            />
          ))}
        </View>
      </Sheet>
    </Card>
  );
}
