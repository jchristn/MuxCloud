import { useState, type FormEvent } from 'react';
import { useTranslation } from 'react-i18next';
import { ErrorBanner } from '../../components/ErrorBanner';
import { Icon } from '../../components/Icon';
import { labelKey } from '../../lib/labels';
import type { TenantSummary } from '../../types';
import { Field } from './AuthLayout';

const CODE = /^(\d{6}|[a-z0-9]{5}-[a-z0-9]{5})$/i;

/** Second sign-in step when MFA is on: a six-digit authenticator code or a recovery code. */
export function MfaStep({ onSubmit, onCancel }: { onSubmit: (code: string) => Promise<void>; onCancel: () => void }) {
  const { t } = useTranslation();
  const [code, setCode] = useState('');
  const [touched, setTouched] = useState(false);
  const [busy, setBusy] = useState(false);
  const [error, setError] = useState<unknown>(null);
  const invalid = touched && !CODE.test(code.trim());

  const submit = async (event: FormEvent) => {
    event.preventDefault();
    setTouched(true);
    if (!CODE.test(code.trim())) return;
    setBusy(true);
    setError(null);
    try {
      await onSubmit(code.trim());
    } catch (e) {
      setError(e);
      setBusy(false);
    }
  };

  return (
    <form className="form-stack" onSubmit={submit} noValidate data-testid="mfa-step">
      {error ? <ErrorBanner error={error} /> : null}
      <Field
        id="mfa-code"
        label={t('signin.mfaCode')}
        error={invalid ? t('signin.mfaCodeInvalid') : null}
        hint={t('signin.mfaHint')}
      >
        <input
          id="mfa-code"
          className="input mono"
          inputMode="text"
          autoComplete="one-time-code"
          value={code}
          onChange={(e) => setCode(e.target.value)}
          onBlur={() => code && setTouched(true)}
          aria-invalid={invalid}
          aria-describedby="mfa-code-msg"
          autoFocus
        />
      </Field>
      <button type="submit" className="btn btn-primary btn-block btn-lg" disabled={busy}>
        {busy ? <span className="spinner spinner-sm on-accent" aria-hidden="true" /> : null}
        {t('signin.verify')}
      </button>
      <button type="button" className="btn btn-ghost btn-block" onClick={onCancel} disabled={busy}>
        {t('signin.startOver')}
      </button>
    </form>
  );
}

/** Sign-in step for a user in several tenants: pick the one this session acts in. */
export function TenantStep({
  tenants,
  onSelect,
  onCancel,
}: {
  tenants: TenantSummary[];
  onSelect: (tenantId: string) => Promise<void>;
  onCancel: () => void;
}) {
  const { t } = useTranslation();
  const [busy, setBusy] = useState<string | null>(null);
  const [error, setError] = useState<unknown>(null);

  const pick = async (tenantId: string) => {
    setBusy(tenantId);
    setError(null);
    try {
      await onSelect(tenantId);
    } catch (e) {
      setError(e);
      setBusy(null);
    }
  };

  return (
    <div className="form-stack" data-testid="tenant-step">
      {error ? <ErrorBanner error={error} /> : null}
      <ul className="choice-list" aria-label={t('signin.tenantList')}>
        {tenants.map((tenant) => {
          const role = labelKey('role', tenant.role);
          return (
            <li key={tenant.tenantId}>
              <button
                type="button"
                className="choice"
                onClick={() => void pick(tenant.tenantId)}
                disabled={busy !== null}
              >
                <Icon name={tenant.isPersonal ? 'user' : 'users'} />
                <span className="choice-body">
                  <span className="choice-title">{tenant.isPersonal ? t('tenant.personal') : tenant.name}</span>
                  <span className="choice-sub">{role ? t(role) : tenant.role}</span>
                </span>
                {busy === tenant.tenantId ? (
                  <span className="spinner spinner-sm" aria-hidden="true" />
                ) : (
                  <Icon name="chevronRight" className="flip-rtl" />
                )}
              </button>
            </li>
          );
        })}
      </ul>
      <button type="button" className="btn btn-ghost btn-block" onClick={onCancel} disabled={busy !== null}>
        {t('signin.startOver')}
      </button>
    </div>
  );
}
