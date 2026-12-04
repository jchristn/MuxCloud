import { useState } from 'react';
import { Alert, RefreshControl, View } from 'react-native';
import { Stack, useLocalSearchParams } from 'expo-router';
import { useTranslation } from 'react-i18next';
import { ObjectForm } from '@/components/ObjectForm';
import { Sheet } from '@/components/Sheet';
import { Badge, Button, ErrorBox, ListRow, Loading, Screen, T } from '@/components/ui';
import { listAll } from '@/relay/machineApi';
import { useAsync } from '@/state/useAsync';
import { useMachineApi } from '@/state/useMachineApi';
import { copyId } from '@/lib/palettes';
import type { MuxPalette, MuxPaletteActive } from '@/types/mux';
import { spacing } from '@/theme/palette';

/** The machine's color palettes (shared by its terminal, desktop app, dashboard, and VS Code): choose, customize, delete. */
export default function Palettes() {
  const { machineId } = useLocalSearchParams<{ machineId: string }>();
  const { t } = useTranslation();
  const api = useMachineApi(machineId);
  const list = useAsync(
    () =>
      Promise.all([listAll((q) => api.palettes.listPalettes(q)), api.palettes.getActivePalette()]).then(([palettes, choice]): { palettes: MuxPalette[]; choice: MuxPaletteActive } => ({
        palettes,
        choice,
      })),
    [api],
  );
  const [editing, setEditing] = useState<MuxPalette | null>(null);
  const [error, setError] = useState<unknown>(null);
  const [busy, setBusy] = useState(false);
  const data = list.data;
  const active = data?.choice.active ?? 'system';

  const activate = async (id: string) => {
    try {
      await api.palettes.setActivePalette({ id });
      await list.reload();
    } catch (e) {
      setError(e);
    }
  };

  /** Saves and activates: a built-in is read-only, so editing one saves a custom copy based on it. */
  const save = async () => {
    if (!editing) return;
    setBusy(true);
    try {
      let id = editing.id;
      if (editing.builtIn) {
        id = copyId(
          editing.id,
          (data?.palettes ?? []).map((x) => x.id),
        );
        await api.palettes.createPalette({ ...editing, id, builtIn: false, base: editing.id });
      } else {
        await api.palettes.replacePalette(editing.id, editing);
      }
      await api.palettes.setActivePalette({ id });
      await list.reload();
      setEditing(null);
    } catch (e) {
      setError(e);
    } finally {
      setBusy(false);
    }
  };

  const remove = (p: MuxPalette) =>
    Alert.alert(t('mobile.form.deleteTitle', { name: p.name }), t('mobile.form.deleteBody'), [
      { text: t('common.cancel'), style: 'cancel' },
      {
        text: t('common.delete'),
        style: 'destructive',
        onPress: async () => {
          try {
            await api.palettes.deletePalette(p.id);
            setEditing(null);
            await list.reload();
          } catch (e) {
            setError(e);
          }
        },
      },
    ]);

  return (
    <Screen refreshControl={<RefreshControl refreshing={list.loading && !!data} onRefresh={() => void list.reload()} />}>
      <Stack.Screen options={{ title: t('mobile.manage.palettes') }} />
      <T variant="muted">{t('mobile.manage.palettesIntro')}</T>
      {list.loading && !data ? <Loading /> : null}
      {list.error ? <ErrorBox error={list.error} onRetry={() => void list.reload()} /> : null}
      {error ? <ErrorBox error={error} /> : null}
      <View style={{ marginHorizontal: -spacing.lg }}>
        <ListRow title={t('mobile.palettes.system')} selected={active === 'system'} onPress={() => void activate('system')} />
        {(data?.palettes ?? []).map((p) => (
          <ListRow
            key={p.id}
            title={p.name}
            subtitle={p.dark ? t('mobile.palettes.dark') : t('mobile.palettes.light')}
            selected={active === p.id}
            leading={<View style={{ width: 22, height: 22, borderRadius: 11, backgroundColor: p.colors?.accent ?? p.colors?.Accent ?? '#888' }} />}
            trailing={p.builtIn ? <Badge label={t('mobile.palettes.builtIn')} /> : <Badge tone="info" label={t('mobile.palettes.custom')} />}
            onPress={() => void activate(p.id)}
            onLongPress={() => setEditing(JSON.parse(JSON.stringify(p)) as MuxPalette)}
          />
        ))}
      </View>
      <T variant="small">{t('mobile.palettes.longPress')}</T>
      <Sheet
        visible={editing !== null}
        title={editing?.name ?? ''}
        onClose={() => setEditing(null)}
        footer={
          <>
            <Button title={editing?.builtIn ? t('mobile.palettes.saveCopy') : t('common.save')} busy={busy} onPress={() => void save()} />
            {editing && !editing.builtIn ? <Button title={t('common.delete')} kind="danger" onPress={() => remove(editing)} /> : null}
          </>
        }
      >
        {editing ? (
          <ObjectForm
            value={{ name: editing.name, dark: editing.dark, colors: editing.colors }}
            onChange={(v) => setEditing({ ...editing, name: String(v.name ?? ''), dark: !!v.dark, colors: (v.colors ?? {}) as Record<string, string | null> })}
          />
        ) : null}
      </Sheet>
    </Screen>
  );
}
