import { useState } from 'react';
import { useTranslation } from 'react-i18next';
import { Button, ErrorBox, Field } from '@/components/ui';

/** A six-digit authenticator code, or a recovery code such as `abcde-12345`. */
export const MFA_CODE = /^(\d{6}|[a-z0-9]{5}-[a-z0-9]{5})$/i;

/** Second sign-in step when MFA is on: an authenticator code or a recovery code (REST_API.md "POST /auth/login/mfa"). */
export function MfaStep({ onSubmit, onCancel }: { onSubmit: (code: string) => Promise<void>; onCancel: () => void }) {
  const { t } = useTranslation();
  const [code, setCode] = useState('');
  const [touched, setTouched] = useState(false);
  const [busy, setBusy] = useState(false);
  const [error, setError] = useState<unknown>(null);
  const valid = MFA_CODE.test(code.trim());

  const submit = async () => {
    setTouched(true);
    if (!valid) return;
    setBusy(true);
    setError(null);
    try {
      await onSubmit(code.trim());
    } catch (e) {
      setError(e);
    } finally {
      setBusy(false);
    }
  };

  return (
    <>
      {error ? <ErrorBox error={error} /> : null}
      <Field
        testID="mfa-code"
        label={t('signin.mfaCode')}
        hint={t('signin.mfaHint')}
        error={touched && !valid ? t('signin.mfaCodeInvalid') : null}
        value={code}
        onChangeText={setCode}
        autoCapitalize="none"
        autoCorrect={false}
        autoComplete="one-time-code"
        textContentType="oneTimeCode"
        autoFocus
        onSubmitEditing={() => void submit()}
      />
      <Button testID="mfa-verify" title={t('signin.verify')} busy={busy} onPress={() => void submit()} />
      <Button title={t('signin.startOver')} kind="ghost" disabled={busy} onPress={onCancel} />
    </>
  );
}
