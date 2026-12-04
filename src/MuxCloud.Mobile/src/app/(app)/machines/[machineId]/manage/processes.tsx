import { useEffect, useRef, useState } from 'react';
import { Alert, RefreshControl, ScrollView, View, type ScrollViewInstance } from 'react-native';
import * as Clipboard from 'expo-clipboard';
import { Stack, useLocalSearchParams } from 'expo-router';
import { useTranslation } from 'react-i18next';
import { formatRelativeTime } from '@dashboard/lib';
import { Sheet } from '@/components/Sheet';
import { Badge, Button, Empty, ErrorBox, KeyValues, ListRow, Loading, Notice, Screen, T } from '@/components/ui';
import { isMissingRoute } from '@/lib/routeSupport';
import { listAll } from '@/relay/machineApi';
import { useAsync } from '@/state/useAsync';
import { useMachineApi } from '@/state/useMachineApi';
import type { MuxProcess, MuxProcessOutput } from '@/types/mux';
import { useTheme } from '@/theme/ThemeContext';
import { font, radius, spacing } from '@/theme/palette';

/** How often an open output view and the list refresh while something is still running. */
const POLL_MS = 3000;
/** Trailing output characters shown for an open process. */
const OUTPUT_CHARS = 20000;

/**
 * Background processes the model started with tools (dev servers, watchers, long builds), like the desktop's /processes:
 * list them, read their output (refreshing while they run), stop one or all, and clear the finished ones.
 */
export default function ProcessesScreen() {
  const { machineId } = useLocalSearchParams<{ machineId: string }>();
  const { t, i18n } = useTranslation();
  const p = useTheme();
  const api = useMachineApi(machineId);
  const list = useAsync(() => listAll((q) => api.runs.listProcesses(q)), [api]);
  const [open, setOpen] = useState<MuxProcess | null>(null);
  const [output, setOutput] = useState<MuxProcessOutput | null>(null);
  const [error, setError] = useState<unknown>(null);
  const [message, setMessage] = useState<string | null>(null);
  const [copied, setCopied] = useState(false);
  const scroll = useRef<ScrollViewInstance>(null);
  const items = list.data ?? [];
  const running = items.filter((x) => x.running).length;
  const reload = list.reload;

  // Keep the list fresh while any process runs.
  useEffect(() => {
    if (running === 0) return;
    const timer = setInterval(() => void reload(), POLL_MS);
    return () => clearInterval(timer);
  }, [running, reload]);

  // Follow the open process's output until it exits.
  const openId = open?.id;
  const stillRunning = output ? output.running : true;
  useEffect(() => {
    if (!openId) return;
    let alive = true;
    const load = () =>
      api.runs
        .getProcessOutput(openId, { chars: OUTPUT_CHARS })
        .then((o) => alive && setOutput(o))
        .catch((e) => alive && setError(e));
    void load();
    if (!stillRunning) return;
    const timer = setInterval(() => void load(), POLL_MS);
    return () => {
      alive = false;
      clearInterval(timer);
    };
  }, [api, openId, stillRunning]);

  const stopNow = async (x: MuxProcess) => {
    setError(null);
    try {
      const after = await api.runs.stopProcess(x.id);
      void list.reload();
      if (open?.id === x.id) setOutput(after);
    } catch (e) {
      setError(e);
    }
  };

  /** Stopping sends the process a stop signal, so it asks first (audit MOB-9). */
  const stop = (x: MuxProcess) =>
    Alert.alert(t('mobile.processes.stopTitle', { name: x.name || x.command || x.id }), t('mobile.processes.stopBody'), [
      { text: t('common.cancel'), style: 'cancel' },
      { text: t('mobile.processes.stop'), style: 'destructive', onPress: () => void stopNow(x) },
    ]);

  const stopAll = () =>
    Alert.alert(t('mobile.processes.stopAllTitle', { count: running }), t('mobile.processes.stopAllBody'), [
      { text: t('common.cancel'), style: 'cancel' },
      {
        text: t('mobile.processes.stopAll'),
        style: 'destructive',
        onPress: async () => {
          try {
            const r = await api.runs.stopAllProcesses();
            setMessage(t('mobile.processes.stopped', { count: r.stoppedCount ?? 0 }));
            void list.reload();
          } catch (e) {
            setError(e);
          }
        },
      },
    ]);

  const clearNow = async () => {
    setError(null);
    try {
      const r = await api.runs.clearProcesses({ state: 'exited' });
      setMessage(t('mobile.processes.cleared', { count: r.deletedCount ?? 0 }));
      void list.reload();
    } catch (e) {
      setError(e);
    }
  };

  /** Clearing drops the finished processes and their output, so it asks first, as the machine's dashboard does. */
  const clear = () =>
    Alert.alert(t('mobile.processes.clearTitle'), t('mobile.processes.clearBody'), [
      { text: t('common.cancel'), style: 'cancel' },
      { text: t('mobile.processes.clear'), style: 'destructive', onPress: () => void clearNow() },
    ]);

  const status = (x: MuxProcess) =>
    x.running ? (
      <Badge tone="success" label={t('mobile.processes.running')} />
    ) : x.stoppedByUser ? (
      <Badge label={t('mobile.processes.stoppedByUser')} />
    ) : (
      <Badge tone={x.exitCode ? 'danger' : 'neutral'} label={t('mobile.processes.exited', { code: x.exitCode ?? 0 })} />
    );

  return (
    <Screen refreshControl={<RefreshControl refreshing={list.loading && !!list.data} onRefresh={() => void list.reload()} />}>
      <Stack.Screen options={{ title: t('mobile.processes.title') }} />
      <T variant="muted">{t('mobile.processes.intro')}</T>
      <View style={{ flexDirection: 'row', gap: spacing.sm, flexWrap: 'wrap' }}>
        <Button title={t('mobile.processes.stopAll')} kind="danger" disabled={running === 0} onPress={stopAll} />
        <Button title={t('mobile.processes.clear')} kind="secondary" disabled={items.every((x) => x.running)} onPress={() => void clear()} />
      </View>
      {message ? <Notice tone="success" text={message} /> : null}
      {isMissingRoute(list.error) ? <Notice tone="warning" text={t('mobile.common.unsupported')} /> : list.error ? <ErrorBox error={list.error} onRetry={() => void list.reload()} /> : null}
      {error ? <ErrorBox error={error} /> : null}
      {list.loading && !list.data ? <Loading /> : null}
      {list.data && items.length === 0 ? <Empty title={t('mobile.processes.none')} body={t('mobile.processes.noneBody')} /> : null}
      <View style={{ marginHorizontal: -spacing.lg }}>
        {items.map((x) => (
          <ListRow
            key={x.id}
            title={x.name || x.command}
            subtitle={[
              x.name ? x.command : '',
              formatRelativeTime(i18n.language, x.startedUtc),
              x.unreadChars ? t('mobile.processes.unread', { count: x.unreadChars }) : '',
            ]
              .filter(Boolean)
              .join(' · ')}
            trailing={status(x)}
            onPress={() => {
              setOutput(null);
              setCopied(false);
              setOpen(x);
            }}
          />
        ))}
      </View>

      <Sheet
        visible={open !== null}
        title={open?.name || open?.command || ''}
        onClose={() => setOpen(null)}
        footer={
          <>
            {output?.running ? <Button title={t('mobile.processes.stop')} kind="danger" onPress={() => open && void stop(open)} /> : null}
            <Button
              title={copied ? t('common.copied') : t('mobile.processes.copyOutput')}
              kind="secondary"
              disabled={!output?.text}
              onPress={() => {
                void Clipboard.setStringAsync(output?.text ?? '');
                setCopied(true);
              }}
            />
          </>
        }
      >
        {open ? (
          <KeyValues
            rows={[
              [t('mobile.processes.command'), open.command],
              [t('mobile.memory.folder'), open.workingDirectory || '–'],
              [t('mobile.processes.pid'), open.processId ? String(open.processId) : '–'],
              [
                t('mobile.turn.status'),
                output ? (output.running ? t('mobile.processes.running') : t('mobile.processes.exited', { code: output.exitCode ?? 0 })) : '…',
              ],
            ]}
          />
        ) : null}
        {!output ? <Loading /> : null}
        {output ? (
          <View style={{ backgroundColor: p.panelAlt, borderRadius: radius.md, maxHeight: 360, direction: 'ltr' }}>
            <ScrollView
              ref={scroll}
              onContentSizeChange={() => scroll.current?.scrollToEnd({ animated: false })}
              contentContainerStyle={{ padding: spacing.md }}
            >
              <T variant="mono" selectable style={{ fontSize: font.mono - 1 }}>
                {output.text || t('mobile.processes.noOutput')}
              </T>
            </ScrollView>
          </View>
        ) : null}
      </Sheet>
    </Screen>
  );
}
