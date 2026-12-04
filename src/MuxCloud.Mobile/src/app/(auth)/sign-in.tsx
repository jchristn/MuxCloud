import { useState } from 'react';
import { router } from 'expo-router';
import { useTranslation } from 'react-i18next';
import { ApiError } from '@dashboard/api';
import type { SignInStep } from '@/auth/AuthController';
import { AuthFrame } from '@/components/AuthFrame';
import { MfaStep } from '@/components/auth/MfaStep';
import { TenantStep } from '@/components/auth/TenantStep';
import { Button, ErrorBox, Field } from '@/components/ui';
import { useAuth } from '@/state/AuthContext';
import { usePrefs } from '@/state/PrefsContext';

/** Sign in: email and password, then an MFA code or a tenant choice when the server asks for one. */
export default function SignIn() {
  const { t } = useTranslation();
  const { auth } = useAuth();
  const { prefs, update } = usePrefs();
  const [email, setEmail] = useState(prefs.lastEmail);
  const [password, setPassword] = useState('');
  const [busy, setBusy] = useState(false);
  const [error, setError] = useState<unknown>(null);
  const [step, setStep] = useState<SignInStep | null>(null);

  const advance = (next: SignInStep) => {
    if (next.kind === 'signedIn') {
      update({ lastEmail: email.trim() });
      router.replace('/machines');
    } else {
      setStep(next);
    }
  };

  const submit = async () => {
    if (!email.trim() || !password) return;
    setBusy(true);
    setError(null);
    try {
      advance(await auth.signIn(email, password));
    } catch (e) {
      if (e instanceof ApiError && e.code === 'EmailNotVerified') {
        router.push({ pathname: '/verify', params: { email: email.trim() } });
      } else {
        setError(e);
      }
    } finally {
      setBusy(false);
    }
  };

  const startOver = () => {
    setStep(null);
    setPassword('');
  };

  if (step?.kind === 'mfa') {
    return (
      <AuthFrame title={t('signin.mfaTitle')} subtitle={t('signin.mfaSubtitle')}>
        <MfaStep onSubmit={async (code) => advance(await auth.finishMfa(step.mfaToken, code))} onCancel={startOver} />
      </AuthFrame>
    );
  }

  if (step?.kind === 'tenant') {
    return (
      <AuthFrame title={t('signin.tenantTitle')} subtitle={t('signin.tenantSubtitle')}>
        <TenantStep tenants={step.tenants} onSelect={async (tenantId) => advance(await auth.selectTenant(tenantId, step.selectionToken))} onCancel={startOver} />
      </AuthFrame>
    );
  }

  return (
    <AuthFrame title={t('auth.loginTitle')} subtitle={t('auth.loginSubtitle')}>
      <Field testID="email" label={t('common.email')} value={email} onChangeText={setEmail} autoCapitalize="none" autoComplete="email" keyboardType="email-address" textContentType="username" autoCorrect={false} />
      <Field testID="password" label={t('auth.password')} value={password} onChangeText={setPassword} secureTextEntry autoComplete="current-password" textContentType="password" onSubmitEditing={() => void submit()} />
      {error ? <ErrorBox error={error} /> : null}
      <Button testID="sign-in" title={busy ? t('auth.signingIn') : t('auth.signIn')} busy={busy} onPress={() => void submit()} disabled={!email.trim() || !password} />
      <Button title={t('auth.forgotLink')} kind="ghost" onPress={() => router.push('/forgot')} />
      <Button title={t('auth.noAccount') + ' ' + t('auth.createAccount')} kind="secondary" onPress={() => router.push('/sign-up')} />
    </AuthFrame>
  );
}
