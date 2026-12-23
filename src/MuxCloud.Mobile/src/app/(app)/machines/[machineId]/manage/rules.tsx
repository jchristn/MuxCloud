import { useState } from 'react';
import { RefreshControl, View } from 'react-native';
import { Stack, useLocalSearchParams } from 'expo-router';
import { useTranslation } from 'react-i18next';
import { ApiError, relayError } from '@dashboard/api';
import { Badge, Button, Card, Empty, ErrorBox, Field, Loading, Notice, Screen, Section, Segmented, T, ToggleRow } from '@/components/ui';
import { moveRow, RULE_ACTIONS, ruleRows, rulesRequest, ruleSummary, type ApprovalRule, type RuleRow } from '@/lib/approvalRules';
import { isMissingRoute } from '@/lib/routeSupport';
import { useAsync } from '@/state/useAsync';
import { useMachineApi } from '@/state/useMachineApi';
import { spacing } from '@/theme/palette';

/** True for the 403 a machine answers when remote tool approval is off and the caller is Mux Cloud. */
function isRemoteOff(error: unknown): boolean {
  const e = relayError(error);
  return e instanceof ApiError && e.status === 403;
}

/**
 * Approval rules (mux 3.1, the dashboard's Approval rules view): the user's ordered rules, edited and saved with
 * `PUT /settings/approval-rules`, and the open project's rules, read only. A machine without the route shows the
 * update-mux notice.
 */
export default function Rules() {
  const { machineId } = useLocalSearchParams<{ machineId: string }>();
  const { t } = useTranslation();
  const api = useMachineApi(machineId);
  const data = useAsync(() => api.settings.getApprovalRules(), [api]);
  const [rows, setRows] = useState<RuleRow[]>([]);
  const [busy, setBusy] = useState(false);
  const [error, setError] = useState<unknown>(null);
  const [saved, setSaved] = useState(false);

  // Rebuild the editable rows whenever new rules arrive (adjusted during render, not in an effect).
  const [seen, setSeen] = useState(data.data);
  if (data.data !== seen) {
    setSeen(data.data);
    if (data.data) setRows(ruleRows(data.data.rules as ApprovalRule[]));
  }

  const save = async () => {
    setBusy(true);
    setError(null);
    setSaved(false);
    try {
      await api.settings.putApprovalRules(rulesRequest(rows));
      await data.reload();
      setSaved(true);
    } catch (e) {
      setError(e);
    } finally {
      setBusy(false);
    }
  };

  const set = (index: number, patch: Partial<RuleRow>) => setRows((list) => list.map((r, i) => (i === index ? { ...r, ...patch } : r)));
  const d = data.data;
  const missing = isMissingRoute(data.error);

  return (
    <Screen refreshControl={<RefreshControl refreshing={data.loading && !!d} onRefresh={() => void data.reload()} />}>
      <Stack.Screen options={{ title: t('mobile.manage.rules') }} />
      <T variant="muted">{t('mobile.manage.rulesIntro')}</T>
      {data.loading && !d ? <Loading /> : null}
      {missing ? <Notice tone="warning" text={t('mobile.common.unsupported')} /> : data.error ? <ErrorBox error={data.error} onRetry={() => void data.reload()} /> : null}
      {d ? (
        <>
          {d.warnings.map((w) => (
            <Notice key={w} tone="warning" text={w} />
          ))}
          <T variant="small">{t('mobile.rules.order')}</T>
          {rows.length === 0 ? <Empty title={t('mobile.rules.none')} body={t('mobile.rules.noneBody')} /> : null}
          {rows.map((r, i) => (
            <Card key={i}>
              <Field label={t('mobile.rules.tool')} hint={t('mobile.rules.toolHint')} value={r.tool} onChangeText={(tool) => set(i, { tool })} autoCapitalize="none" autoCorrect={false} />
              <Field label={t('mobile.rules.pattern')} hint={t('mobile.rules.patternHint')} value={r.pattern} onChangeText={(pattern) => set(i, { pattern })} autoCapitalize="none" autoCorrect={false} />
              <Segmented label={t('mobile.rules.action')} value={r.action} onChange={(action) => set(i, { action })} options={RULE_ACTIONS.map((a) => ({ value: a, label: t('mobile.rules.' + a) }))} />
              {r.action === 'deny' ? <ToggleRow label={t('mobile.rules.hard')} value={r.hard} onChange={(hard) => set(i, { hard })} /> : null}
              <Field label={t('mobile.rules.description')} value={r.description} onChangeText={(description) => set(i, { description })} />
              <View style={{ flexDirection: 'row', flexWrap: 'wrap', gap: spacing.sm }}>
                <Button title={t('mobile.rules.moveUp')} kind="ghost" compact disabled={i === 0} onPress={() => setRows((list) => moveRow(list, i, -1))} />
                <Button title={t('mobile.rules.moveDown')} kind="ghost" compact disabled={i === rows.length - 1} onPress={() => setRows((list) => moveRow(list, i, 1))} />
                <Button title={t('common.delete')} kind="ghost" compact onPress={() => setRows((list) => list.filter((_, j) => j !== i))} />
              </View>
            </Card>
          ))}
          <Button title={t('mobile.rules.add')} kind="secondary" onPress={() => setRows((list) => [...list, { tool: '', pattern: '', action: 'allow', hard: false, description: '' }])} />
          {error ? isRemoteOff(error) ? <Notice tone="warning" text={t('mobile.rules.remoteOff')} /> : <ErrorBox error={error} /> : null}
          {saved ? <Notice tone="success" text={t('mobile.manage.saved')} /> : null}
          <Button title={busy ? t('common.saving') : t('common.save')} busy={busy} onPress={() => void save()} />
          {d.projectRules.length > 0 ? (
            <Section title={t('mobile.rules.project')}>
              <T variant="small">{t('mobile.rules.projectFile', { file: d.projectFile })}</T>
              {!d.projectTrusted ? <Notice tone="warning" text={t('mobile.rules.untrusted')} /> : null}
              {d.projectRules.map((r, i) => (
                <Card key={i}>
                  <T variant="mono">{ruleSummary(r)}</T>
                  {r.description ? <T variant="small">{r.description}</T> : null}
                  {!r.applied ? <Badge label={t('mobile.rules.notApplied')} tone="warning" /> : null}
                </Card>
              ))}
            </Section>
          ) : null}
        </>
      ) : null}
    </Screen>
  );
}
