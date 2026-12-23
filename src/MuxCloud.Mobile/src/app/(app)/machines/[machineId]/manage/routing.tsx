import { useState } from 'react';
import { RefreshControl, View } from 'react-native';
import { Stack, useLocalSearchParams } from 'expo-router';
import { useTranslation } from 'react-i18next';
import { Button, Card, Empty, ErrorBox, Field, Loading, Notice, Screen, Section, Segmented, T } from '@/components/ui';
import { moveRow } from '@/lib/approvalRules';
import {
  CALL_KINDS,
  conditionSummary,
  emptyRule,
  profileRows,
  ROUTE_MODES,
  routingProblems,
  routingRequest,
  usd,
  type RouteProfile,
  type RouteProfileRow,
  type RouteRuleRow,
} from '@/lib/routing';
import { isMissingRoute } from '@/lib/routeSupport';
import { useAsync } from '@/state/useAsync';
import { useMachineApi } from '@/state/useMachineApi';
import { spacing } from '@/theme/palette';

const OFF = '\u0000off';
const MODE_KEYS = { plan: 'mobile.routing.mode_plan', normal: 'mobile.routing.mode_normal' } as const;
const KIND_KEYS = { main: 'mobile.routing.kind_main', compaction: 'mobile.routing.kind_compaction', summary: 'mobile.routing.kind_summary', title: 'mobile.routing.kind_title' } as const;

/**
 * Model routing (mux 3.1, the dashboard's Model routing view): the routing profiles from routing.json with their
 * ordered rules, the active profile, and the spend caps with today's spend. Saved with `PUT /settings/routing`; the caps
 * themselves are settings (Settings, limits). A machine without the route shows the update-mux notice.
 */
export default function Routing() {
  const { machineId } = useLocalSearchParams<{ machineId: string }>();
  const { t } = useTranslation();
  const api = useMachineApi(machineId);
  const data = useAsync(() => api.settings.getRoutingSettings(), [api]);
  const [rows, setRows] = useState<RouteProfileRow[]>([]);
  const [active, setActive] = useState<string>(OFF);
  const [editing, setEditing] = useState(0);
  const [busy, setBusy] = useState(false);
  const [error, setError] = useState<unknown>(null);
  const [saved, setSaved] = useState(false);

  // Rebuild the editable rows whenever new settings arrive (adjusted during render, not in an effect).
  const [seen, setSeen] = useState(data.data);
  if (data.data !== seen) {
    setSeen(data.data);
    if (data.data) {
      setRows(profileRows(data.data.profiles as RouteProfile[]));
      setActive(data.data.activeProfile ?? OFF);
      setEditing(0);
    }
  }

  const d = data.data;
  const missing = isMissingRoute(data.error);
  const endpoints = d?.endpoints ?? [];
  const profile = rows[editing];
  const problems = routingProblems(rows);
  const capText = (v: number | null | undefined) => (v == null || v <= 0 ? t('mobile.routing.capOff') : usd(v));

  const save = async () => {
    if (problems.length > 0) return;
    setBusy(true);
    setError(null);
    setSaved(false);
    try {
      await api.settings.putRoutingSettings(routingRequest(rows, active === OFF ? null : active));
      await data.reload();
      setSaved(true);
    } catch (e) {
      setError(e);
    } finally {
      setBusy(false);
    }
  };

  const setProfile = (patch: Partial<RouteProfileRow>) => setRows((list) => list.map((p, i) => (i === editing ? { ...p, ...patch } : p)));
  const setRules = (fn: (rules: RouteRuleRow[]) => RouteRuleRow[]) => setRows((list) => list.map((p, i) => (i === editing ? { ...p, rules: fn(p.rules) } : p)));
  const setRule = (index: number, patch: Partial<RouteRuleRow>) => setRules((rules) => rules.map((r, i) => (i === index ? { ...r, ...patch } : r)));
  const addProfile = () => {
    setRows((list) => [...list, { name: t('mobile.routing.newProfile', { n: list.length + 1 }), description: '', rules: [] }]);
    setEditing(rows.length);
  };
  const deleteProfile = () => {
    if (profile && active.toLowerCase() === profile.name.toLowerCase()) setActive(OFF);
    setRows((list) => list.filter((_, i) => i !== editing));
    setEditing(0);
  };

  return (
    <Screen refreshControl={<RefreshControl refreshing={data.loading && !!d} onRefresh={() => void data.reload()} />}>
      <Stack.Screen options={{ title: t('mobile.manage.routing') }} />
      <T variant="muted">{t('mobile.manage.routingIntro')}</T>
      {data.loading && !d ? <Loading /> : null}
      {missing ? <Notice tone="warning" text={t('mobile.common.unsupported')} /> : data.error ? <ErrorBox error={data.error} onRetry={() => void data.reload()} /> : null}
      {d ? (
        <>
          <Notice tone="info" text={t('mobile.routing.spendLine', { today: usd(d.spendTodayUsd), run: capText(d.limits?.maxRunUsd), day: capText(d.limits?.maxDailyUsd) })} />
          {d.warnings.map((w) => (
            <Notice key={w} tone="warning" text={w} />
          ))}
          <Segmented
            label={t('mobile.routing.active')}
            scroll
            value={active}
            onChange={setActive}
            options={[{ value: OFF, label: t('mobile.routing.off') }, ...rows.filter((p) => p.name.trim()).map((p) => ({ value: p.name.trim(), label: p.name.trim() }))]}
          />
          <T variant="small">{t('mobile.routing.activeHint')}</T>
          {rows.length === 0 ? <Empty title={t('mobile.routing.empty')} /> : null}
          {rows.length > 1 ? (
            <Segmented label={t('mobile.routing.editing')} scroll value={String(editing)} onChange={(v) => setEditing(Number(v))} options={rows.map((p, i) => ({ value: String(i), label: p.name || '#' + (i + 1) }))} />
          ) : null}
          {profile ? (
            <Section title={t('mobile.routing.rulesOf', { name: profile.name })}>
              <Field label={t('mobile.routing.profileName')} value={profile.name} onChangeText={(name) => setProfile({ name })} autoCapitalize="none" autoCorrect={false} />
              <Field label={t('mobile.routing.description')} value={profile.description} onChangeText={(description) => setProfile({ description })} />
              <T variant="small">{t('mobile.routing.order')}</T>
              {profile.rules.length === 0 ? <T variant="muted">{t('mobile.routing.emptyRules')}</T> : null}
              {profile.rules.map((r, i) => (
                <Card key={i}>
                  <T variant="mono">{(r.name || t('mobile.routing.ruleN', { n: i + 1 })) + ': ' + conditionSummary(r, t('mobile.routing.catchAll'))}</T>
                  <Field label={t('mobile.routing.name')} hint={t('mobile.routing.nameHint')} value={r.name} onChangeText={(name) => setRule(i, { name })} />
                  <Segmented label={t('mobile.routing.endpoint')} scroll value={r.endpoint} onChange={(endpoint) => setRule(i, { endpoint })} options={[...new Set([...endpoints, ...(r.endpoint ? [r.endpoint] : [])])].map((e) => ({ value: e, label: endpoints.includes(e) ? e : t('mobile.routing.unknownEndpoint', { name: e }) }))} />
                  {endpoints.length === 0 ? <T variant="small">{t('mobile.routing.noEndpoints')}</T> : null}
                  <Segmented label={t('mobile.routing.mode')} value={r.mode} onChange={(mode) => setRule(i, { mode })} options={[{ value: '' as const, label: t('mobile.routing.any') }, ...ROUTE_MODES.map((m) => ({ value: m, label: t(MODE_KEYS[m]) }))]} />
                  <Segmented label={t('mobile.routing.callKind')} scroll value={r.callKind} onChange={(callKind) => setRule(i, { callKind })} options={[{ value: '' as const, label: t('mobile.routing.any') }, ...CALL_KINDS.map((k) => ({ value: k, label: t(KIND_KEYS[k]) }))]} />
                  <Field label={t('mobile.routing.subagent')} hint={t('mobile.routing.subagentHint')} value={r.subagent} onChangeText={(subagent) => setRule(i, { subagent })} autoCapitalize="none" autoCorrect={false} />
                  <Field label={t('mobile.routing.context')} value={r.contextAbovePercent} onChangeText={(contextAbovePercent) => setRule(i, { contextAbovePercent })} keyboardType="numeric" />
                  <Field label={t('mobile.routing.spendAbove')} value={r.spendTodayAboveUsd} onChangeText={(spendTodayAboveUsd) => setRule(i, { spendTodayAboveUsd })} keyboardType="decimal-pad" />
                  <View style={{ flexDirection: 'row', flexWrap: 'wrap', gap: spacing.sm }}>
                    <Button title={t('mobile.rules.moveUp')} kind="ghost" compact disabled={i === 0} onPress={() => setRules((rules) => moveRow(rules, i, -1))} />
                    <Button title={t('mobile.rules.moveDown')} kind="ghost" compact disabled={i === profile.rules.length - 1} onPress={() => setRules((rules) => moveRow(rules, i, 1))} />
                    <Button title={t('common.delete')} kind="ghost" compact onPress={() => setRules((rules) => rules.filter((_, j) => j !== i))} />
                  </View>
                </Card>
              ))}
              <Button title={t('mobile.routing.addRule')} kind="secondary" onPress={() => setRules((rules) => [...rules, emptyRule(endpoints[0] ?? '')])} />
              <Button title={t('mobile.routing.deleteProfile')} kind="ghost" onPress={deleteProfile} />
            </Section>
          ) : null}
          <Button title={t('mobile.routing.addProfile')} kind="secondary" onPress={addProfile} />
          {problems.map((k) => (
            <Notice key={k} tone="warning" text={t(k)} />
          ))}
          {error ? <ErrorBox error={error} /> : null}
          {saved ? <Notice tone="success" text={t('mobile.manage.saved')} /> : null}
          <Button title={busy ? t('common.saving') : t('common.save')} busy={busy} disabled={problems.length > 0} onPress={() => void save()} />
        </>
      ) : null}
    </Screen>
  );
}
