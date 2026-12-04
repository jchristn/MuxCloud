import { useState } from 'react';
import { Alert, RefreshControl, View } from 'react-native';
import { Stack } from 'expo-router';
import { useTranslation } from 'react-i18next';
import { credentialsApi } from '@dashboard/api';
import { formatRelativeTime } from '@dashboard/lib';
import type { Credential, CredentialCreated, Page } from '@dashboard/types';
import { SecretValue } from '@/components/account/SecretValue';
import { credentialState, EXPIRY_CHOICES, expiryFor, type ExpiryChoice } from '@/lib/credentials';
import { Badge, Button, Card, Empty, ErrorBox, Field, ListRow, Loading, Notice, Screen, Section, Segmented, T } from '@/components/ui';
import { useAuth } from '@/state/AuthContext';
import { useAsync } from '@/state/useAsync';
import { spacing } from '@/theme/palette';

const PAGE_SIZE = 25;

/**
 * API keys (REST_API.md "API key credentials"): the caller's own keys in the session's tenant. A new key's secret is
 * shown once; revoking asks first.
 */
export default function Credentials() {
  const { t, i18n } = useTranslation();
  const { auth } = useAuth();
  const [pages, setPages] = useState(1);
  const list = useAsync<Page<Credential>[]>(
    () => Promise.all(Array.from({ length: pages }, (_, i) => credentialsApi.list(auth.client, { pageNumber: i + 1, pageSize: PAGE_SIZE, sortBy: 'createdUtc', sortDir: 'desc' }))),
    [auth, pages],
  );
  const [creating, setCreating] = useState(false);
  const [name, setName] = useState('');
  const [expiry, setExpiry] = useState<ExpiryChoice>('90');
  const [created, setCreated] = useState<CredentialCreated | null>(null);
  const [busy, setBusy] = useState(false);
  const [error, setError] = useState<unknown>(null);
  const [done, setDone] = useState<string | null>(null);

  const items = (list.data ?? []).flatMap((page) => page.items);
  const last = list.data?.[list.data.length - 1];
  const more = !!last && last.pageNumber < (last.totalPages ?? 0);

  const create = async () => {
    setBusy(true);
    setError(null);
    setDone(null);
    try {
      setCreated(await credentialsApi.create(auth.client, { name: name.trim(), expiresUtc: expiryFor(expiry) }));
      setCreating(false);
      setName('');
      await list.reload();
    } catch (e) {
      setError(e);
    } finally {
      setBusy(false);
    }
  };

  const revoke = (credential: Credential) =>
    Alert.alert(t('credentials.revokeTitle', { name: credential.name }), t('credentials.revokeBody'), [
      { text: t('common.cancel'), style: 'cancel' },
      {
        text: t('credentials.revoke'),
        style: 'destructive',
        onPress: async () => {
          setError(null);
          try {
            await credentialsApi.revoke(auth.client, credential.id);
            setDone(t('credentials.revokedToast', { count: 1 }));
            await list.reload();
          } catch (e) {
            setError(e);
          }
        },
      },
    ]);

  const state = (c: Credential) => {
    const value = credentialState(c);
    const tone = value === 'revoked' ? 'danger' : value === 'expired' ? 'warning' : 'success';
    return <Badge tone={tone} label={t('credentials.' + value)} />;
  };

  return (
    <Screen refreshControl={<RefreshControl refreshing={list.loading && !!list.data} onRefresh={() => void list.reload()} />}>
      <Stack.Screen options={{ title: t('credentials.title') }} />
      <T variant="muted">{t('credentials.subtitle')}</T>
      {error ? <ErrorBox error={error} /> : null}
      {done ? <Notice tone="success" text={done} /> : null}

      {created ? (
        <Card>
          <T variant="title">{t('credentials.createdTitle')}</T>
          <Notice tone="warning" text={t('credentials.secretOnce')} />
          <SecretValue label={t('credentials.accessKey')} value={created.credential.accessKey} />
          <SecretValue testID="credential-secret" label={t('credentials.secretKey')} value={created.secretKey} />
          <T variant="small">{t('credentials.usage')}</T>
          <Button title={t('credentials.savedIt')} onPress={() => setCreated(null)} />
        </Card>
      ) : null}

      {creating ? (
        <Card>
          <T variant="title">{t('credentials.createTitle')}</T>
          <T variant="muted">{t('credentials.createSubtitle')}</T>
          <Field testID="credential-name" label={t('credentials.name')} hint={t('credentials.nameHint')} value={name} onChangeText={setName} maxLength={100} />
          <Segmented
            label={t('credentials.expires')}
            value={expiry}
            onChange={setExpiry}
            options={EXPIRY_CHOICES.map((d) => ({ value: d, label: d === 'never' ? t('credentials.never') : t('credentials.expiresInDays', { count: Number(d) }) }))}
          />
          <Button testID="credential-create" title={t('credentials.create')} busy={busy} disabled={!name.trim()} onPress={() => void create()} />
          <Button title={t('common.cancel')} kind="ghost" onPress={() => setCreating(false)} />
        </Card>
      ) : (
        <Button title={t('credentials.create')} kind="secondary" onPress={() => setCreating(true)} />
      )}

      {list.error && !list.data ? <ErrorBox error={list.error} onRetry={() => void list.reload()} /> : null}
      {!list.data && !list.error ? <Loading /> : null}
      {list.data && items.length === 0 ? <Empty title={t('credentials.empty')} body={t('credentials.emptyBody')} /> : null}
      {items.length > 0 ? (
        <Section title={t('credentials.title')}>
          <View style={{ marginHorizontal: -spacing.lg }}>
            {items.map((c) => (
              <ListRow
                key={c.id}
                title={c.name}
                subtitle={[
                  c.accessKey,
                  t('credentials.endsWith', { last4: c.secretLast4 }),
                  c.lastUsedUtc ? t('audit.filterLine', { name: t('credentials.lastUsed'), value: formatRelativeTime(i18n.language, c.lastUsedUtc) }) : t('credentials.neverUsed'),
                ].join('\n')}
                trailing={
                  <View style={{ alignItems: 'flex-end', gap: spacing.xs }}>
                    {state(c)}
                    {c.revokedUtc ? null : <Button compact kind="secondary" title={t('credentials.revoke')} onPress={() => revoke(c)} />}
                  </View>
                }
              />
            ))}
          </View>
          {more ? <Button title={t('mobile.secure.loadMore')} kind="ghost" busy={list.loading} onPress={() => setPages((n) => n + 1)} /> : null}
        </Section>
      ) : null}
    </Screen>
  );
}
