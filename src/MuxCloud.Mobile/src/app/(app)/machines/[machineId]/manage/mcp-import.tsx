import { useState } from 'react';
import { RefreshControl, View } from 'react-native';
import { router, Stack, useLocalSearchParams } from 'expo-router';
import { useTranslation } from 'react-i18next';
import { Badge, Button, Card, Empty, ErrorBox, ListRow, Loading, Notice, Screen, Section, T, ToggleRow } from '@/components/ui';
import { defaultSelection, groupBySource, importRequest, reasonKey, type ImportCandidate, type ImportSource } from '@/lib/mcpImport';
import { isMissingRoute } from '@/lib/routeSupport';
import { useAsync } from '@/state/useAsync';
import { useMachineApi } from '@/state/useMachineApi';
import { spacing } from '@/theme/palette';

function toggle(list: string[], id: string): string[] {
  return list.includes(id) ? list.filter((x) => x !== id) : [...list, id];
}

/**
 * Import MCP servers from the other tools on the machine (mux 3.1 `mux mcp import`): one checkbox per server, grouped by
 * the config file it came from, an opt-in per literal secret, and "do not offer again" per file. Skipped servers show
 * why, in the app's language. A machine without the route shows the update-mux notice.
 */
export default function McpImport() {
  const { machineId } = useLocalSearchParams<{ machineId: string }>();
  const { t } = useTranslation();
  const api = useMachineApi(machineId);
  const data = useAsync(() => api.mcpServers.listMcpImportCandidates(), [api]);
  const [selected, setSelected] = useState<string[]>([]);
  const [secrets, setSecrets] = useState<string[]>([]);
  const [decline, setDecline] = useState<string[]>([]);
  const [busy, setBusy] = useState(false);
  const [error, setError] = useState<unknown>(null);
  const [done, setDone] = useState<{ imported: number; errors: string[] } | null>(null);

  const candidates = (data.data?.candidates ?? []) as unknown as ImportCandidate[];
  const sources = (data.data?.sources ?? []) as unknown as ImportSource[];
  const [seen, setSeen] = useState(data.data);
  if (data.data !== seen) {
    setSeen(data.data);
    if (data.data) setSelected(defaultSelection(candidates, sources));
  }

  const submit = async () => {
    setBusy(true);
    setError(null);
    setDone(null);
    try {
      const r = await api.mcpServers.importMcpServers(importRequest(candidates, selected, secrets, decline));
      setDone({ imported: r.imported.length, errors: r.errors });
      await data.reload();
    } catch (e) {
      setError(e);
    } finally {
      setBusy(false);
    }
  };

  const chosen = importRequest(candidates, selected, secrets, decline).candidates.length;

  return (
    <Screen refreshControl={<RefreshControl refreshing={data.loading && !!data.data} onRefresh={() => void data.reload()} />}>
      <Stack.Screen options={{ title: t('mobile.mcpImport.title') }} />
      <T variant="muted">{t('mobile.mcpImport.intro')}</T>
      {data.loading && !data.data ? <Loading /> : null}
      {isMissingRoute(data.error) ? <Notice tone="warning" text={t('mobile.common.unsupported')} /> : data.error ? <ErrorBox error={data.error} onRetry={() => void data.reload()} /> : null}
      {data.data && candidates.length === 0 ? <Empty title={t('mobile.mcpImport.none')} /> : null}
      {groupBySource(candidates).map((g) => (
        <Section key={g.sourceKey} title={g.sourceName}>
          <View style={{ marginHorizontal: -spacing.lg }}>
            {g.items.map((c) => {
              const reason = reasonKey(c.reasonCode);
              return (
                <View key={c.id}>
                  <ListRow
                    testID={'import-' + c.id}
                    title={c.name}
                    subtitle={c.importable ? undefined : reason ? t(reason) : (c.reason ?? c.status)}
                    selected={selected.includes(c.id)}
                    trailing={c.scope === 'project' ? <Badge label={t('mobile.mcpImport.project')} tone="info" /> : null}
                    onPress={c.importable ? () => setSelected((l) => toggle(l, c.id)) : undefined}
                  />
                  {c.importable && selected.includes(c.id) && c.secrets.length > 0 ? (
                    <View style={{ paddingHorizontal: spacing.lg }}>
                      <ToggleRow
                        label={t('mobile.mcpImport.secret', { key: c.secrets.map((x) => x.key).join(', ') })}
                        value={secrets.includes(c.id)}
                        onChange={() => setSecrets((l) => toggle(l, c.id))}
                      />
                    </View>
                  ) : null}
                </View>
              );
            })}
          </View>
          <ToggleRow label={t('mobile.mcpImport.decline', { source: g.sourceName })} value={decline.includes(g.sourceKey)} onChange={() => setDecline((l) => toggle(l, g.sourceKey))} />
        </Section>
      ))}
      {candidates.some((c) => c.secrets.length > 0) ? <T variant="small">{t('mobile.mcpImport.secretsHint')}</T> : null}
      {error ? <ErrorBox error={error} /> : null}
      {done ? (
        <Card>
          <Notice tone="success" text={t('mobile.mcpImport.imported', { count: done.imported })} />
          {done.errors.length > 0 ? <Notice tone="warning" text={t('mobile.mcpImport.errors', { list: done.errors.join('; ') })} /> : null}
          <Button title={t('mobile.common.back')} kind="secondary" onPress={() => router.back()} />
        </Card>
      ) : null}
      {data.data && candidates.length > 0 ? (
        <Button testID="import-submit" title={t('mobile.mcpImport.import', { count: chosen })} busy={busy} disabled={chosen === 0 && decline.length === 0} onPress={() => void submit()} />
      ) : null}
    </Screen>
  );
}
