import { useState } from 'react';
import { Alert, RefreshControl, View } from 'react-native';
import { Stack, useLocalSearchParams } from 'expo-router';
import { useTranslation } from 'react-i18next';
import { ApiError, relayError } from '@dashboard/api';
import { formatRelativeTime } from '@dashboard/lib';
import { Badge, Button, Empty, ErrorBox, Field, ListRow, Loading, Notice, Screen, T } from '@/components/ui';
import { listAll } from '@/relay/machineApi';
import { useAsync } from '@/state/useAsync';
import { useMachineApi } from '@/state/useMachineApi';
import type { MuxWorktree } from '@/types/mux';
import { spacing } from '@/theme/palette';

/** The isolated git worktrees mux keeps for subagents and jobs in a repository: list, prune, and remove. */
export default function WorktreesScreen() {
  const { machineId, folder: initialFolder } = useLocalSearchParams<{ machineId: string; folder?: string }>();
  const { t, i18n } = useTranslation();
  const api = useMachineApi(machineId);
  const [folderInput, setFolderInput] = useState(initialFolder ?? '');
  const [folder, setFolder] = useState(initialFolder ?? '');
  const list = useAsync(() => listAll((q) => api.worktrees.listWorktrees({ ...q, workingDirectory: folder || undefined })), [api, folder]);
  const [error, setError] = useState<unknown>(null);
  const [message, setMessage] = useState<string | null>(null);
  const items = list.data ?? [];

  const prune = async () => {
    setError(null);
    try {
      const removed = (await api.worktrees.pruneWorktrees({ workingDirectory: folder || undefined }))?.pruned ?? [];
      setMessage(removed.length ? t('mobile.worktrees.pruned', { count: removed.length }) : t('mobile.worktrees.nothingToPrune'));
      void list.reload();
    } catch (e) {
      setError(e);
    }
  };

  /** Pruning removes worktrees from disk, so it asks first (audit MOB-9). */
  const confirmPrune = () =>
    Alert.alert(t('mobile.worktrees.prune'), t('mobile.worktrees.pruneHint'), [
      { text: t('common.cancel'), style: 'cancel' },
      { text: t('mobile.worktrees.prune'), style: 'destructive', onPress: () => void prune() },
    ]);

  const remove = (w: MuxWorktree, force = false) =>
    Alert.alert(t('mobile.form.deleteTitle', { name: w.name }), force ? t('mobile.worktrees.forceBody') : t('mobile.worktrees.removeBody'), [
      { text: t('common.cancel'), style: 'cancel' },
      {
        text: force ? t('mobile.worktrees.forceRemove') : t('common.delete'),
        style: 'destructive',
        onPress: async () => {
          setError(null);
          try {
            await api.worktrees.removeWorktree(w.name, { force, workingDirectory: folder || undefined });
            void list.reload();
          } catch (e) {
            // 409: removing it would lose uncommitted changes or unmerged commits.
            const failure = relayError(e);
            if (failure instanceof ApiError && failure.status === 409 && !force) remove(w, true);
            else setError(e);
          }
        },
      },
    ]);

  return (
    <Screen refreshControl={<RefreshControl refreshing={list.loading && !!list.data} onRefresh={() => void list.reload()} />}>
      <Stack.Screen options={{ title: t('mobile.worktrees.title') }} />
      <T variant="muted">{t('mobile.worktrees.intro')}</T>
      <Field
        label={t('mobile.memory.folder')}
        hint={t('mobile.worktrees.folderHint')}
        placeholder={t('mobile.new.folderPlaceholder')}
        value={folderInput}
        onChangeText={setFolderInput}
        onSubmitEditing={() => setFolder(folderInput.trim())}
        onBlur={() => setFolder(folderInput.trim())}
        autoCapitalize="none"
        autoCorrect={false}
        grow
      />
      <Button title={t('mobile.worktrees.prune')} kind="secondary" onPress={confirmPrune} disabled={!list.data} accessibilityHint={t('mobile.worktrees.pruneHint')} />
      {message ? <Notice tone="success" text={message} /> : null}
      {/* 400: the folder is not inside a git repository, which is normal (worktrees only exist in repositories). */}
      {(relayError(list.error) as ApiError | null)?.status === 400 ? (
        <Notice text={t('mobile.worktrees.notGit')} />
      ) : list.error ? (
        <ErrorBox error={list.error} onRetry={() => void list.reload()} />
      ) : null}
      {error ? <ErrorBox error={error} /> : null}
      {list.loading && !list.data ? <Loading /> : null}
      {list.data && items.length === 0 ? <Empty title={t('mobile.worktrees.none')} body={t('mobile.worktrees.noneBody')} /> : null}
      <View style={{ marginHorizontal: -spacing.lg }}>
        {items.map((w) => (
          <ListRow
            key={w.name}
            title={w.name}
            subtitle={[w.branch, w.kind, w.createdUtc ? formatRelativeTime(i18n.language, w.createdUtc) : ''].filter(Boolean).join(' · ')}
            trailing={
              <View style={{ alignItems: 'flex-end', gap: spacing.xs }}>
                {w.dirty ? <Badge label={t('mobile.worktrees.dirty')} tone="warning" /> : null}
                {w.commitsAhead > 0 ? <Badge label={t('mobile.worktrees.ahead', { count: w.commitsAhead })} tone="info" /> : null}
                {!w.exists ? <Badge label={t('mobile.worktrees.missing')} tone="danger" /> : null}
              </View>
            }
            onPress={() => remove(w)}
            accessibilityLabel={w.name + '. ' + t('mobile.worktrees.tapToRemove')}
          />
        ))}
      </View>
      {items.length > 0 ? <T variant="small">{t('mobile.worktrees.tapToRemove')}</T> : null}
    </Screen>
  );
}
