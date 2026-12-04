import { useCallback, useEffect, useState, type FormEvent, type ReactNode } from 'react';
import { useTranslation } from 'react-i18next';
import { mfaApi } from '../../api';
import { api } from '../../apiClient';
import { Banner } from '../../components/Banner';
import { CopyButton } from '../../components/CopyButton';
import { ErrorBanner } from '../../components/ErrorBanner';
import { FormField, useServerFieldErrors } from '../../components/FormField';
import { Modal } from '../../components/Modal';
import { PageHeader } from '../../components/PageHeader';
import { PasswordInput } from '../../components/PasswordInput';
import { usePageTitle } from '../../context/PageTitleContext';
import { useToast } from '../../context/ToastContext';
import { useLocale } from '../../i18n/runtime';
import { formatNumber } from '../../lib/format';
import type { MfaEnrollment, MfaStatus } from '../../types';

const SIX_DIGITS = /^\d{6}$/;

/** A modal form step: optional password and code fields, inline validation, and the server's field errors. */
function StepModal({
  title,
  body,
  askPassword,
  askCode,
  submitLabel,
  danger,
  onSubmit,
  onClose,
  children,
}: {
  title: string;
  body?: string;
  askPassword?: boolean;
  askCode?: boolean;
  submitLabel: string;
  danger?: boolean;
  onSubmit: (password: string, code: string) => Promise<void>;
  onClose: () => void;
  children?: ReactNode;
}) {
  const { t } = useTranslation();
  const [password, setPassword] = useState('');
  const [code, setCode] = useState('');
  const [touched, setTouched] = useState(false);
  const [busy, setBusy] = useState(false);
  const [error, setError] = useState<unknown>(null);
  const server = useServerFieldErrors(error);
  const passwordMessage = touched && askPassword && !password ? t('auth.passwordRequired') : server('password');
  const codeMessage = touched && askCode && !SIX_DIGITS.test(code.trim()) ? t('security.codeInvalid') : server('code');

  const submit = async (event: FormEvent) => {
    event.preventDefault();
    setTouched(true);
    if ((askPassword && !password) || (askCode && !SIX_DIGITS.test(code.trim()))) return;
    setBusy(true);
    setError(null);
    try {
      await onSubmit(password, code.trim());
    } catch (e) {
      setError(e);
      setBusy(false);
    }
  };

  return (
    <Modal
      title={title}
      size="sm"
      onClose={onClose}
      blocking={busy}
      footer={
        <>
          <button type="button" className="btn" onClick={onClose} disabled={busy}>
            {t('common.cancel')}
          </button>
          <button
            type="submit"
            form="mfa-step-form"
            className={'btn ' + (danger ? 'btn-danger' : 'btn-primary')}
            disabled={busy}
          >
            {submitLabel}
          </button>
        </>
      }
    >
      <form id="mfa-step-form" className="form-stack" onSubmit={submit} noValidate>
        {error && !server('password') && !server('code') ? <ErrorBanner error={error} /> : null}
        {body ? <p>{body}</p> : null}
        {children}
        {askPassword ? (
          <FormField id="mfa-password" label={t('auth.password')} error={passwordMessage}>
            <PasswordInput
              id="mfa-password"
              autoComplete="current-password"
              value={password}
              onChange={(e) => setPassword(e.target.value)}
              aria-invalid={!!passwordMessage}
              aria-describedby="mfa-password-msg"
              data-autofocus
            />
          </FormField>
        ) : null}
        {askCode ? (
          <FormField id="mfa-code-input" label={t('security.code')} error={codeMessage} hint={t('security.codeHint')}>
            <input
              id="mfa-code-input"
              className="input mono"
              inputMode="numeric"
              autoComplete="one-time-code"
              maxLength={6}
              value={code}
              onChange={(e) => setCode(e.target.value)}
              aria-invalid={!!codeMessage}
              aria-describedby="mfa-code-input-msg"
              data-autofocus={askPassword ? undefined : true}
            />
          </FormField>
        ) : null}
      </form>
    </Modal>
  );
}

/** Recovery codes, shown once after turning MFA on or generating new ones. */
function RecoveryCodesModal({ codes, onClose }: { codes: string[]; onClose: () => void }) {
  const { t } = useTranslation();
  return (
    <Modal
      title={t('security.recoveryTitle')}
      onClose={onClose}
      blocking
      footer={
        <>
          <CopyButton value={codes.join('\n')} label={t('security.copyCodes')} />
          <button type="button" className="btn btn-primary" onClick={onClose} data-autofocus>
            {t('security.savedCodes')}
          </button>
        </>
      }
    >
      <div className="form-stack" data-testid="recovery-codes">
        <Banner tone="warning">{t('security.recoveryOnce')}</Banner>
        <ul className="recovery-codes" aria-label={t('security.recoveryTitle')}>
          {codes.map((c) => (
            <li key={c}>{c}</li>
          ))}
        </ul>
      </div>
    </Modal>
  );
}

type Step = 'enroll' | 'confirm' | 'regenerate' | 'disable' | null;

/** Multi-factor authentication for the signed-in user (REST_API.md "Multi-factor authentication"). */
export function SecurityPage() {
  const { t } = useTranslation();
  const locale = useLocale();
  const toast = useToast();
  usePageTitle(t('security.title'));
  const [status, setStatus] = useState<MfaStatus | null>(null);
  const [error, setError] = useState<unknown>(null);
  const [step, setStep] = useState<Step>(null);
  const [enrollment, setEnrollment] = useState<MfaEnrollment | null>(null);
  const [codes, setCodes] = useState<string[] | null>(null);

  const load = useCallback(async () => {
    setError(null);
    try {
      setStatus(await mfaApi.status(api));
    } catch (e) {
      setError(e);
    }
  }, []);

  useEffect(() => {
    void load();
  }, [load]);

  const done = async (message: string, recovery?: string[]) => {
    setStep(null);
    setEnrollment(null);
    if (recovery) setCodes(recovery);
    toast.success(message);
    await load();
  };

  return (
    <div className="page">
      <PageHeader title={t('security.title')} subtitle={t('security.subtitle')} />
      <section className="section panel" data-testid="mfa-panel">
        <h2 className="section-title">{t('security.mfa')}</h2>
        {error ? <ErrorBanner error={error} title={t('security.loadFailed')} onRetry={() => void load()} /> : null}
        {status === null && !error ? <span className="spinner" aria-hidden="true" /> : null}
        {status ? (
          <div className="form-stack">
            <dl className="kv">
              <dt>{t('common.status')}</dt>
              <dd>
                <span className={'pill ' + (status.enabled ? 'pill-success' : 'pill-warning')}>
                  {status.enabled ? t('security.on') : t('security.off')}
                </span>
              </dd>
              {status.enabled ? (
                <>
                  <dt>{t('security.recoveryLeft')}</dt>
                  <dd>{formatNumber(locale, status.recoveryCodesRemaining)}</dd>
                </>
              ) : null}
            </dl>
            <p className="small muted">{status.enabled ? t('security.onHint') : t('security.offHint')}</p>
            {status.enabled && status.recoveryCodesRemaining <= 2 ? (
              <Banner tone="warning">{t('security.recoveryLow')}</Banner>
            ) : null}
            <div className="row">
              {status.enabled ? (
                <>
                  <button type="button" className="btn" onClick={() => setStep('regenerate')}>
                    {t('security.newCodes')}
                  </button>
                  <button type="button" className="btn btn-danger" onClick={() => setStep('disable')}>
                    {t('security.turnOff')}
                  </button>
                </>
              ) : (
                <button type="button" className="btn btn-primary" onClick={() => setStep('enroll')}>
                  {status.pending ? t('security.resume') : t('security.turnOn')}
                </button>
              )}
            </div>
          </div>
        ) : null}
      </section>

      {step === 'enroll' ? (
        <StepModal
          title={t('security.turnOn')}
          body={t('security.enrollBody')}
          askPassword
          submitLabel={t('common.continue')}
          onClose={() => setStep(null)}
          onSubmit={async (password) => {
            setEnrollment(await mfaApi.enroll(api, password));
            setStep('confirm');
          }}
        />
      ) : null}
      {step === 'confirm' && enrollment ? (
        <StepModal
          title={t('security.confirmTitle')}
          body={t('security.confirmBody')}
          askCode
          submitLabel={t('security.turnOn')}
          onClose={() => setStep(null)}
          onSubmit={async (_password, code) => {
            const result = await mfaApi.confirm(api, code);
            await done(t('security.turnedOn'), result.recoveryCodes);
          }}
        >
          <FormField id="mfa-secret" label={t('security.secret')} hint={t('security.secretHint')}>
            <div className="secret-box" data-testid="mfa-secret">
              <code id="mfa-secret">{enrollment.secret}</code>
              <CopyButton value={enrollment.secret} />
            </div>
          </FormField>
          <FormField id="mfa-uri" label={t('security.setupLink')}>
            <div className="secret-box">
              <code id="mfa-uri" className="truncate">
                {enrollment.otpauthUri}
              </code>
              <CopyButton value={enrollment.otpauthUri} />
            </div>
          </FormField>
        </StepModal>
      ) : null}
      {step === 'regenerate' ? (
        <StepModal
          title={t('security.newCodes')}
          body={t('security.newCodesBody')}
          askCode
          submitLabel={t('security.newCodes')}
          onClose={() => setStep(null)}
          onSubmit={async (_password, code) => {
            const result = await mfaApi.recoveryCodes(api, code);
            await done(t('security.codesReplaced'), result.recoveryCodes);
          }}
        />
      ) : null}
      {step === 'disable' ? (
        <StepModal
          title={t('security.turnOff')}
          body={t('security.turnOffBody')}
          askPassword
          askCode
          danger
          submitLabel={t('security.turnOff')}
          onClose={() => setStep(null)}
          onSubmit={async (password, code) => {
            await mfaApi.disable(api, password, code);
            await done(t('security.turnedOff'));
          }}
        />
      ) : null}
      {codes ? <RecoveryCodesModal codes={codes} onClose={() => setCodes(null)} /> : null}
    </div>
  );
}
