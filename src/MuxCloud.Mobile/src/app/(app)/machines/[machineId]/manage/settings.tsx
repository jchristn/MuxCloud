import { useState } from 'react';
import { RefreshControl } from 'react-native';
import { Stack, useLocalSearchParams } from 'expo-router';
import { useTranslation } from 'react-i18next';
import { ObjectForm, type FieldHints } from '@/components/ObjectForm';
import { Button, ErrorBox, Loading, Notice, Screen } from '@/components/ui';
import { settingsPatch } from '@/lib/settingsPatch';
import { useAsync } from '@/state/useAsync';
import { useMachineApi } from '@/state/useMachineApi';

/**
 * The machine's mux settings (GET/PUT /settings), every field, including the REST and Mux Cloud blocks. Under the parity
 * rule nothing is read-only here that is editable locally; secrets stay masked exactly as the machine masks them.
 */
const HINTS: FieldHints = {
  defaultApprovalPolicy: { options: ['ask', 'auto', 'deny'] },
  compactionStrategy: { options: ['summary', 'trim'] },
  defaultEnqueueBehavior: { options: ['ask', 'run_now', 'queue_after', 'add_to_focused'] },
  largeFileMode: { options: ['map', 'summarize', 'truncate'] },
  'rest.apiKey': { secret: true, nullable: true },
  'rest.apiKeySet': { readOnly: true },
  'cloud.machineSecret': { secret: true, nullable: true },
  'cloud.machineSecretSet': { readOnly: true },
  'cloud.allowRemoteToolApproval': {
    hint: 'When off, runs started through Mux Cloud deny every tool that needs approval. Local runs are unaffected.',
  },
};

export default function SettingsScreen() {
  const { machineId } = useLocalSearchParams<{ machineId: string }>();
  const { t } = useTranslation();
  // Newer /settings fields (a machine whose mux lacks them simply does not send them, and they do not appear).
  const hints: FieldHints = {
    ...HINTS,
    systemPromptPath: { nullable: true, hint: t('mobile.settingsForm.systemPromptPath') },
    maxTokenBudget: { numeric: true, hint: t('mobile.settingsForm.maxTokenBudget') },
    contextWindowSafetyMarginPercent: { hint: t('mobile.settingsForm.safetyMargin') },
    tokenEstimationRatio: { hint: t('mobile.settingsForm.tokenRatio') },
    skillRefreshIntervalSeconds: { hint: t('mobile.settingsForm.skillRefresh') },
    skillsDirectory: { nullable: true, hint: t('mobile.settingsForm.skillsDirectory') },
    telemetryEnabled: { hint: t('mobile.settingsForm.telemetry') },
  };
  const api = useMachineApi(machineId);
  const settings = useAsync(() => api.settings.getSettings().then((s): Record<string, unknown> => ({ ...s })), [api]);
  const [draft, setDraft] = useState<Record<string, unknown> | null>(null);
  const [busy, setBusy] = useState(false);
  const [error, setError] = useState<unknown>(null);
  const [saved, setSaved] = useState(false);

  // Start a fresh draft whenever settings load or save (adjusted during render, not in an effect).
  const [seen, setSeen] = useState(settings.data);
  if (settings.data !== seen) {
    setSeen(settings.data);
    if (settings.data) setDraft(settings.data);
  }

  const save = async () => {
    if (!draft) return;
    setBusy(true);
    setError(null);
    setSaved(false);
    try {
      // Only the fields that changed (PATCH, validated per field), as the machine's own dashboard saves them.
      const patch = settingsPatch(settings.data ?? {}, draft);
      if (patch) await api.settings.patchSettings(patch);
      await settings.reload();
      setSaved(true);
    } catch (e) {
      setError(e);
    } finally {
      setBusy(false);
    }
  };

  return (
    <Screen refreshControl={<RefreshControl refreshing={settings.loading && !!draft} onRefresh={() => void settings.reload()} />}>
      <Stack.Screen options={{ title: t('mobile.manage.settings') }} />
      <Notice text={t('mobile.manage.settingsRemote')} />
      {settings.loading && !draft ? <Loading /> : null}
      {settings.error ? <ErrorBox error={settings.error} onRetry={() => void settings.reload()} /> : null}
      {draft ? <ObjectForm value={draft} onChange={setDraft} hints={hints} /> : null}
      {error ? <ErrorBox error={error} /> : null}
      {saved ? <Notice tone="success" text={t('mobile.manage.saved')} /> : null}
      {draft ? <Button title={busy ? t('common.saving') : t('common.save')} busy={busy} onPress={() => void save()} /> : null}
    </Screen>
  );
}
