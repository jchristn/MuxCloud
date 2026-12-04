import { useState } from 'react';
import { Alert, RefreshControl, View } from 'react-native';
import { Stack } from 'expo-router';
import * as Linking from 'expo-linking';
import { useTranslation } from 'react-i18next';
import { mfaApi } from '@dashboard/api';
import { formatNumber } from '@dashboard/lib';
import type { MfaEnrollment } from '@dashboard/types';
import { SecretValue } from '@/components/account/SecretValue';
import { Badge, Button, Card, ErrorBox, Field, KeyValues, Loading, Notice, Screen, Section, T } from '@/components/ui';
import { useAuth } from '@/state/AuthContext';
import { useAsync } from '@/state/useAsync';
import { spacing } from '@/theme/palette';

/** What the screen is asking for, beyond the status card. */
type Mode = 'none' | 'enrollPassword' | 'enrollCode' | 'regenerate' | 'disable';

const CODE = /^\d{6}$/;
const RECOVERY_LOW = 3;

/**
 * Two-step sign-in (REST_API.md "Multi-factor authentication"): turn it on with a password, the setup key, and a
 * first code; see the ten recovery codes once; replace them; turn it off with the password and a current code.
 */
export default function Security() {
  const { t, i18n } = useTranslation();
  const { auth } = useAuth();
  const status = useAsync(() => mfaApi.status(auth.client), [auth]);
  const [mode, setMode] = useState<Mode>('none');
  const [password, setPassword] = useState('');
  const [code, setCode] = useState('');
  const [enrollment, setEnrollment] = useState<MfaEnrollment | null>(null);
  const [codes, setCodes] = useState<string[] | null>(null);
  const [busy, setBusy] = useState(false);
  const [error, setError] = useState<unknown>(null);
  const [done, setDone] = useState<string | null>(null);
  const codeValid = CODE.test(code.trim());

  const reset = (next: Mode) => {
    setMode(next);
    setPassword('');
    setCode('');
    setError(null);
  };

  const run = async (action: () => Promise<void>) => {
    setBusy(true);
    setError(null);
    setDone(null);
    try {
      await action();
    } catch (e) {
      setError(e);
    } finally {
      setBusy(false);
    }
  };

  const enroll = () =>
    run(async () => {
      setEnrollment(await mfaApi.enroll(auth.client, password));
      reset('enrollCode');
    });

  const confirm = () =>
    run(async () => {
      const result = await mfaApi.confirm(auth.client, code.trim());
      setCodes(result.recoveryCodes);
      setEnrollment(null);
      reset('none');
      setDone(t('security.turnedOn'));
      await status.reload();
    });

  const regenerate = () =>
    run(async () => {
      const result = await mfaApi.recoveryCodes(auth.client, code.trim());
      setCodes(result.recoveryCodes);
      reset('none');
      setDone(t('security.codesReplaced'));
      await status.reload();
    });

  const disable = () =>
    Alert.alert(t('mobile.secure.turnOffTitle'), t('security.turnOffBody'), [
      { text: t('common.cancel'), style: 'cancel' },
      {
        text: t('security.turnOff'),
        style: 'destructive',
        onPress: () =>
          void run(async () => {
            await mfaApi.disable(auth.client, password, code.trim());
            setCodes(null);
            reset('none');
            setDone(t('security.turnedOff'));
            await status.reload();
          }),
      },
    ]);

  const s = status.data;
  return (
    <Screen refreshControl={<RefreshControl refreshing={status.loading && !!s} onRefresh={() => void status.reload()} />}>
      <Stack.Screen options={{ title: t('security.title') }} />
      <T variant="muted">{t('security.subtitle')}</T>
      {status.error && !s ? <ErrorBox error={status.error} onRetry={() => void status.reload()} /> : null}
      {!s && !status.error ? <Loading /> : null}
      {error ? <ErrorBox error={error} /> : null}
      {done ? <Notice tone="success" text={done} /> : null}

      {codes ? (
        <Card>
          <T variant="title">{t('security.recoveryTitle')}</T>
          <Notice tone="warning" text={t('security.recoveryOnce')} />
          <SecretValue testID="recovery-codes" label={t('security.recoveryTitle')} value={codes.join('\n')} />
          <Button title={t('security.savedCodes')} onPress={() => setCodes(null)} />
        </Card>
      ) : null}

      {s ? (
        <Section title={t('security.mfa')}>
          <View style={{ flexDirection: 'row', gap: spacing.sm }}>
            <Badge tone={s.enabled ? 'success' : 'neutral'} label={s.enabled ? t('security.on') : t('security.off')} />
          </View>
          <T variant="muted">{s.enabled ? t('security.onHint') : t('security.offHint')}</T>
          {s.enabled ? <KeyValues rows={[[t('security.recoveryLeft'), formatNumber(i18n.language, s.recoveryCodesRemaining)]]} /> : null}
          {s.enabled && s.recoveryCodesRemaining <= RECOVERY_LOW ? <Notice tone="warning" text={t('security.recoveryLow')} /> : null}
          {mode === 'none' && !s.enabled ? (
            <Button testID="mfa-turn-on" title={s.pending ? t('security.resume') : t('security.turnOn')} onPress={() => reset('enrollPassword')} />
          ) : null}
          {mode === 'none' && s.enabled ? (
            <View style={{ gap: spacing.sm }}>
              <Button title={t('security.newCodes')} kind="secondary" onPress={() => reset('regenerate')} />
              <Button title={t('security.turnOff')} kind="danger" onPress={() => reset('disable')} />
            </View>
          ) : null}
        </Section>
      ) : null}

      {mode === 'enrollPassword' ? (
        <Card>
          <T>{t('security.enrollBody')}</T>
          <Field testID="mfa-password" label={t('auth.password')} value={password} onChangeText={setPassword} secureTextEntry autoComplete="current-password" />
          <Button title={t('common.continue')} busy={busy} disabled={!password} onPress={() => void enroll()} />
          <Button title={t('common.cancel')} kind="ghost" onPress={() => reset('none')} />
        </Card>
      ) : null}

      {mode === 'enrollCode' && enrollment ? (
        <Card>
          <T variant="title">{t('security.confirmTitle')}</T>
          <T>{t('security.confirmBody')}</T>
          <SecretValue testID="mfa-secret" label={t('security.secret')} value={enrollment.secret} />
          <T variant="small">{t('security.secretHint')}</T>
          <Button title={t('security.setupLink')} kind="secondary" compact onPress={() => void Linking.openURL(enrollment.otpauthUri).catch(() => undefined)} />
          <CodeField value={code} onChange={setCode} invalid={!!code && !codeValid} />
          <Button testID="mfa-confirm" title={t('security.turnOn')} busy={busy} disabled={!codeValid} onPress={() => void confirm()} />
          <Button title={t('common.cancel')} kind="ghost" onPress={() => reset('none')} />
        </Card>
      ) : null}

      {mode === 'regenerate' ? (
        <Card>
          <T>{t('security.newCodesBody')}</T>
          <CodeField value={code} onChange={setCode} invalid={!!code && !codeValid} />
          <Button title={t('security.newCodes')} busy={busy} disabled={!codeValid} onPress={() => void regenerate()} />
          <Button title={t('common.cancel')} kind="ghost" onPress={() => reset('none')} />
        </Card>
      ) : null}

      {mode === 'disable' ? (
        <Card>
          <T>{t('security.turnOffBody')}</T>
          <Field label={t('auth.password')} value={password} onChangeText={setPassword} secureTextEntry autoComplete="current-password" />
          <CodeField value={code} onChange={setCode} invalid={!!code && !codeValid} />
          <Button title={t('security.turnOff')} kind="danger" busy={busy} disabled={!password || !codeValid} onPress={disable} />
          <Button title={t('common.cancel')} kind="ghost" onPress={() => reset('none')} />
        </Card>
      ) : null}
    </Screen>
  );
}

/** The 6-digit authenticator code input. */
function CodeField({ value, onChange, invalid }: { value: string; onChange: (value: string) => void; invalid: boolean }) {
  const { t } = useTranslation();
  return (
    <Field
      testID="mfa-code"
      label={t('security.code')}
      hint={t('security.codeHint')}
      error={invalid ? t('security.codeInvalid') : null}
      value={value}
      onChangeText={onChange}
      keyboardType="number-pad"
      autoComplete="one-time-code"
      textContentType="oneTimeCode"
      maxLength={6}
    />
  );
}
