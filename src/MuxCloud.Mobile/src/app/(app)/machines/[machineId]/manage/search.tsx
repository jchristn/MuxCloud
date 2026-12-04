import { useState } from 'react';
import { Alert, RefreshControl, View } from 'react-native';
import { Stack, useLocalSearchParams } from 'expo-router';
import { useTranslation } from 'react-i18next';
import { Sheet } from '@/components/Sheet';
import { Badge, Button, Empty, ErrorBox, Field, ListRow, Loading, Notice, Screen, Section, Segmented, T, ToggleRow } from '@/components/ui';
import { isMissingRoute } from '@/lib/routeSupport';
import { useAsync } from '@/state/useAsync';
import { useMachineApi } from '@/state/useMachineApi';
import type { MuxSearchProvider } from '@/types/mux';
import { spacing } from '@/theme/palette';

/** A provider being edited; `original` is the stored provider (null for a new one). */
interface Draft {
  original: MuxSearchProvider | null;
  provider: MuxSearchProvider;
  timeout: string;
}

/**
 * Web search providers for the model's web search tool, like the desktop's Search providers window: turn search and
 * fallback on or off, and add, edit, set default, and remove providers. API keys are write-only: a blank key keeps the
 * one the machine has stored.
 */
export default function SearchScreen() {
  const { machineId } = useLocalSearchParams<{ machineId: string }>();
  const { t } = useTranslation();
  const api = useMachineApi(machineId);
  const settings = useAsync(() => api.settings.getSearchSettings(), [api]);
  const [draft, setDraft] = useState<Draft | null>(null);
  const [error, setError] = useState<unknown>(null);
  const [formError, setFormError] = useState<string | null>(null);
  const [busy, setBusy] = useState(false);
  const s = settings.data;
  const types = s?.providerTypes?.length ? s.providerTypes : ['tavily', 'you'];
  const idOf = (pr: MuxSearchProvider) => pr.id || pr.name;

  /** Runs one change (the two switches, or one provider) and reloads; mux 3.0 changes providers one at a time. */
  const save = async (change: () => Promise<unknown>) => {
    setBusy(true);
    setError(null);
    try {
      await change();
      await settings.reload();
      return true;
    } catch (e) {
      setError(e);
      return false;
    } finally {
      setBusy(false);
    }
  };

  const openNew = () => {
    setFormError(null);
    setDraft({
      original: null,
      provider: { name: '', providerType: types[0], endpoint: '', apiKey: '', enabled: true, isDefault: !(s?.providers.length ?? 0), timeoutMs: 15000 },
      timeout: '15000',
    });
  };

  const commit = async () => {
    if (!s || !draft) return;
    const name = draft.provider.name.trim();
    if (!name) return setFormError(t('mobile.search.nameRequired'));
    const original = draft.original;
    if (s.providers.some((pr) => pr.name.toLowerCase() === name.toLowerCase() && pr.name !== original?.name))
      return setFormError(t('mobile.search.nameTaken', { name }));
    const timeout = Number(draft.timeout);
    // The key is sent only when typed: a blank key keeps the one the machine stored.
    const provider: MuxSearchProvider = {
      ...draft.provider,
      name,
      apiKey: draft.provider.apiKey ? draft.provider.apiKey : undefined,
      timeoutMs: Number.isFinite(timeout) && timeout > 0 ? timeout : 15000,
    };
    const saved = await save(async () => {
      if (original) return api.settings.replaceSearchProvider(idOf(original), provider);
      const created = await api.settings.createSearchProvider(provider);
      if (provider.isDefault && !created.isDefault) await api.settings.setDefaultSearchProvider(idOf(created));
    });
    if (saved) setDraft(null);
  };

  const remove = (provider: MuxSearchProvider) =>
    Alert.alert(t('mobile.form.deleteTitle', { name: provider.name }), t('mobile.search.deleteBody'), [
      { text: t('common.cancel'), style: 'cancel' },
      {
        text: t('common.delete'),
        style: 'destructive',
        onPress: async () => {
          try {
            await api.settings.deleteSearchProvider(idOf(provider));
            setDraft(null);
            await settings.reload();
          } catch (e) {
            setError(e);
          }
        },
      },
    ]);

  const makeDefault = (provider: MuxSearchProvider) => void save(() => api.settings.setDefaultSearchProvider(idOf(provider)));

  return (
    <Screen refreshControl={<RefreshControl refreshing={settings.loading && !!s} onRefresh={() => void settings.reload()} />}>
      <Stack.Screen options={{ title: t('mobile.search.title') }} />
      <T variant="muted">{t('mobile.search.intro')}</T>
      {isMissingRoute(settings.error) ? <Notice tone="warning" text={t('mobile.common.unsupported')} /> : settings.error ? <ErrorBox error={settings.error} onRetry={() => void settings.reload()} /> : null}
      {error ? <ErrorBox error={error} /> : null}
      {settings.loading && !s ? <Loading /> : null}
      {s ? (
        <>
          <ToggleRow
            label={t('mobile.search.enabled')}
            hint={t('mobile.search.enabledHint')}
            value={s.enabled}
            disabled={busy}
            onChange={(enabled) => void save(() => api.settings.putSearchSettings({ enabled, allowFallback: s.allowFallback }))}
          />
          <ToggleRow
            label={t('mobile.search.fallback')}
            hint={t('mobile.search.fallbackHint')}
            value={s.allowFallback}
            disabled={busy}
            onChange={(allowFallback) => void save(() => api.settings.putSearchSettings({ enabled: s.enabled, allowFallback }))}
          />
          <Section title={t('mobile.search.providers')} action={<Button compact kind="secondary" title={t('mobile.search.add')} onPress={openNew} />}>
            {s.providers.length === 0 ? <Empty title={t('mobile.search.none')} body={t('mobile.search.noneBody')} /> : null}
            <View style={{ marginHorizontal: -spacing.lg }}>
              {s.providers.map((pr) => (
                <ListRow
                  key={pr.id || pr.name}
                  title={pr.name}
                  subtitle={[pr.providerType, pr.endpoint, pr.apiKeySet ? t('mobile.search.keySet') : t('mobile.search.noKey')].filter(Boolean).join(' · ')}
                  trailing={
                    <View style={{ alignItems: 'flex-end', gap: spacing.xs }}>
                      {pr.isDefault ? <Badge tone="success" label={t('mobile.search.default')} /> : null}
                      {!pr.enabled ? <Badge label={t('common.disabled')} /> : null}
                    </View>
                  }
                  onPress={() => {
                    setFormError(null);
                    setDraft({ original: pr, provider: { ...pr, apiKey: '' }, timeout: String(pr.timeoutMs ?? 15000) });
                  }}
                />
              ))}
            </View>
          </Section>
        </>
      ) : null}

      <Sheet
        visible={draft !== null}
        title={draft?.original ? draft.original.name : t('mobile.search.add')}
        onClose={() => setDraft(null)}
        footer={
          <>
            <Button title={t('common.save')} busy={busy} onPress={() => void commit()} />
            {draft?.original && !draft.provider.isDefault ? (
              <Button title={t('mobile.search.makeDefault')} kind="secondary" onPress={() => draft.original && (makeDefault(draft.original), setDraft(null))} />
            ) : null}
            {draft?.original ? <Button title={t('common.delete')} kind="danger" onPress={() => draft.original && remove(draft.original)} /> : null}
          </>
        }
      >
        {draft ? (
          <>
            <Field
              label={t('mobile.common.name')}
              value={draft.provider.name}
              onChangeText={(name) => setDraft({ ...draft, provider: { ...draft.provider, name } })}
              autoCapitalize="none"
              autoCorrect={false}
            />
            <View style={{ gap: spacing.xs }}>
              <T variant="small" style={{ fontWeight: '600' }}>
                {t('mobile.search.type')}
              </T>
              <Segmented
                value={draft.provider.providerType}
                onChange={(providerType) => setDraft({ ...draft, provider: { ...draft.provider, providerType } })}
                options={types.map((x) => ({ value: x, label: x }))}
              />
            </View>
            <Field
              label={t('mobile.search.endpoint')}
              hint={t('mobile.search.endpointHint')}
              value={draft.provider.endpoint ?? ''}
              onChangeText={(endpoint) => setDraft({ ...draft, provider: { ...draft.provider, endpoint } })}
              autoCapitalize="none"
              autoCorrect={false}
              keyboardType="url"
            />
            <Field
              label={t('mobile.search.apiKey')}
              hint={draft.provider.apiKeySet ? t('mobile.search.apiKeyKeep') : t('mobile.search.apiKeyHint')}
              value={draft.provider.apiKey ?? ''}
              onChangeText={(apiKey) => setDraft({ ...draft, provider: { ...draft.provider, apiKey } })}
              secureTextEntry
              autoCapitalize="none"
              autoCorrect={false}
            />
            <Field
              label={t('mobile.search.timeout')}
              value={draft.timeout}
              onChangeText={(timeout) => setDraft({ ...draft, timeout })}
              keyboardType="number-pad"
            />
            <ToggleRow
              label={t('mobile.search.providerEnabled')}
              value={draft.provider.enabled}
              onChange={(enabled) => setDraft({ ...draft, provider: { ...draft.provider, enabled } })}
            />
            {draft.original === null ? (
              <ToggleRow
                label={t('mobile.search.default')}
                value={draft.provider.isDefault}
                onChange={(isDefault) => setDraft({ ...draft, provider: { ...draft.provider, isDefault } })}
              />
            ) : null}
            {formError ? <Notice tone="danger" text={formError} /> : null}
          </>
        ) : null}
      </Sheet>
    </Screen>
  );
}
