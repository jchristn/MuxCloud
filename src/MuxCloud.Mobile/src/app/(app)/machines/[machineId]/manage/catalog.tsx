import { useState } from 'react';
import { RefreshControl, View } from 'react-native';
import { Stack, useLocalSearchParams } from 'expo-router';
import { useTranslation } from 'react-i18next';
import { Sheet } from '@/components/Sheet';
import { Badge, Button, Empty, ErrorBox, Field, ListRow, Loading, Screen, T } from '@/components/ui';
import { listAll } from '@/relay/machineApi';
import { useAsync } from '@/state/useAsync';
import { useMachineApi } from '@/state/useMachineApi';
import type { MuxPromptCatalogEntry } from '@/types/mux';
import { spacing } from '@/theme/palette';

/** The prompt catalog: every built-in prompt mux uses, with its default, the effective text, and an override. */
export default function Catalog() {
  const { machineId } = useLocalSearchParams<{ machineId: string }>();
  const { t } = useTranslation();
  const api = useMachineApi(machineId);
  const catalog = useAsync(() => listAll((q) => api.prompts.listPromptCatalog(q)), [api]);
  const [editing, setEditing] = useState<{ entry: MuxPromptCatalogEntry; content: string } | null>(null);
  const [busy, setBusy] = useState(false);
  const [error, setError] = useState<unknown>(null);

  const save = async (content: string) => {
    if (!editing) return;
    setBusy(true);
    setError(null);
    try {
      // An empty override restores the coded default (the override is deleted).
      if (content === '') await api.prompts.resetPromptOverride(editing.entry.key);
      else await api.prompts.setPromptOverride(editing.entry.key, { content });
      setEditing(null);
      void catalog.reload();
    } catch (e) {
      setError(e);
    } finally {
      setBusy(false);
    }
  };

  return (
    <Screen refreshControl={<RefreshControl refreshing={catalog.loading && !!catalog.data} onRefresh={() => void catalog.reload()} />}>
      <Stack.Screen options={{ title: t('mobile.manage.catalog') }} />
      <T variant="muted">{t('mobile.manage.catalogIntro')}</T>
      {catalog.loading && !catalog.data ? <Loading /> : null}
      {catalog.error ? <ErrorBox error={catalog.error} onRetry={() => void catalog.reload()} /> : null}
      {catalog.data && catalog.data.length === 0 ? <Empty title={t('mobile.catalog.none')} body={t('mobile.catalog.noneBody')} /> : null}
      <View style={{ marginHorizontal: -spacing.lg }}>
        {(catalog.data ?? []).map((e) => (
          <ListRow
            key={e.key}
            title={e.displayName || e.key}
            subtitle={[e.kind, e.scope, e.description].filter(Boolean).join(' · ')}
            trailing={e.overridden ? <Badge tone="info" label={t('mobile.catalog.overridden')} /> : null}
            onPress={() => setEditing({ entry: e, content: e.effective })}
          />
        ))}
      </View>
      <Sheet
        visible={editing !== null}
        title={editing?.entry.displayName ?? ''}
        onClose={() => setEditing(null)}
        footer={
          editing?.entry.editable ? (
            <>
              {error ? <ErrorBox error={error} /> : null}
              <Button title={t('common.save')} busy={busy} onPress={() => void save(editing.content)} />
              {editing.entry.overridden ? <Button title={t('mobile.catalog.reset')} kind="secondary" onPress={() => void save('')} /> : null}
            </>
          ) : null
        }
      >
        {editing ? (
          <>
            {editing.entry.placeholders.length > 0 ? (
              <T variant="small">{t('mobile.catalog.placeholders', { list: editing.entry.placeholders.join(', ') })}</T>
            ) : null}
            <Field
              label={t('mobile.catalog.effective')}
              multiline
              editable={editing.entry.editable}
              value={editing.content}
              onChangeText={(content) => setEditing({ ...editing, content })}
              style={{ minHeight: 260 }}
              autoCorrect={false}
            />
            <T variant="label">{t('mobile.catalog.default')}</T>
            <T variant="small" selectable>
              {editing.entry.default}
            </T>
          </>
        ) : null}
      </Sheet>
    </Screen>
  );
}
