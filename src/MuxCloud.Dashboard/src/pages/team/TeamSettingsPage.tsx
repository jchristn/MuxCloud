import { useEffect, useRef, useState, type FormEvent } from 'react';
import { useTranslation } from 'react-i18next';
import { useNavigate, useSearchParams } from 'react-router';
import { tenancyApi } from '../../api';
import { api } from '../../apiClient';
import { ConfirmModal } from '../../components/ConfirmModal';
import { CopyableId } from '../../components/CopyButton';
import { ErrorBanner } from '../../components/ErrorBanner';
import { FormField, useServerFieldErrors } from '../../components/FormField';
import { EnumPill } from '../../components/Label';
import { PageHeader } from '../../components/PageHeader';
import { PasswordInput } from '../../components/PasswordInput';
import { useAuth } from '../../context/AuthContext';
import { usePageTitle } from '../../context/PageTitleContext';
import { useToast } from '../../context/ToastContext';
import { Permissions } from '../../lib/permissions';
import type { Member } from '../../types';

const NAME_MAX = 100;

function nameError(value: string): string | null {
  const v = value.trim();
  if (!v) return 'errors.detail.Required';
  return v.length > NAME_MAX ? 'errors.detail.TooLong' : null;
}

/** A one-field name form used for renaming the tenant and creating a team. */
function NameForm({
  id,
  initial,
  submitLabel,
  disabled,
  onSubmit,
  autoFocus,
}: {
  id: string;
  initial: string;
  submitLabel: string;
  disabled?: boolean;
  onSubmit: (name: string) => Promise<void>;
  autoFocus?: boolean;
}) {
  const { t } = useTranslation();
  const [name, setName] = useState(initial);
  const [touched, setTouched] = useState(false);
  const [busy, setBusy] = useState(false);
  const [error, setError] = useState<unknown>(null);
  const server = useServerFieldErrors(error);
  const input = useRef<HTMLInputElement>(null);
  const clientKey = touched ? nameError(name) : null;
  const message = clientKey ? t(clientKey, { max: NAME_MAX }) : server('name');

  useEffect(() => setName(initial), [initial]);
  useEffect(() => {
    if (autoFocus) input.current?.focus();
  }, [autoFocus]);

  const submit = async (event: FormEvent) => {
    event.preventDefault();
    setTouched(true);
    if (nameError(name)) return;
    setBusy(true);
    setError(null);
    try {
      await onSubmit(name.trim());
      setTouched(false);
    } catch (e) {
      setError(e);
    } finally {
      setBusy(false);
    }
  };

  return (
    <form className="form-stack" onSubmit={submit} noValidate>
      {error && !server('name') ? <ErrorBanner error={error} onDismiss={() => setError(null)} /> : null}
      <FormField id={id} label={t('teamSettings.name')} error={message}>
        <input
          ref={input}
          id={id}
          className="input"
          value={name}
          maxLength={NAME_MAX + 20}
          disabled={disabled}
          onChange={(e) => setName(e.target.value)}
          onBlur={() => setTouched(true)}
          aria-invalid={!!message}
          aria-describedby={id + '-msg'}
        />
      </FormField>
      <div className="form-actions">
        <button type="submit" className="btn btn-primary" disabled={busy || disabled}>
          {busy ? t('common.saving') : submitLabel}
        </button>
      </div>
    </form>
  );
}

type Danger = 'transfer' | 'leave' | 'delete' | null;

/** The session tenant's settings: its name, creating a team, and transfer, leave, and delete. */
export function TeamSettingsPage() {
  const { t } = useTranslation();
  const toast = useToast();
  const navigate = useNavigate();
  const [params] = useSearchParams();
  const { tenant, user, can, reload, selectTenant, clear } = useAuth();
  usePageTitle(t('teamSettings.title'));
  const [danger, setDanger] = useState<Danger>(null);
  const [members, setMembers] = useState<Member[]>([]);
  const [transferTo, setTransferTo] = useState('');
  const [password, setPassword] = useState('');
  if (!tenant) return null;
  const personal = tenant.isPersonal;
  const tenantName = personal ? t('tenant.personal') : tenant.name;

  const openTransfer = async () => {
    setDanger('transfer');
    try {
      const page = await tenancyApi.members(api, tenant.tenantId, { pageSize: 1000, sortBy: 'email' });
      setMembers(page.items.filter((m) => m.userId !== user?.id));
    } catch (error) {
      toast.error(error);
    }
  };

  // Leaving or deleting a tenant ends every session in it, this one included: sign in again to pick another tenant.
  const signedOut = () => {
    clear();
    navigate('/login', { replace: true });
  };

  return (
    <div className="page">
      <PageHeader title={t('teamSettings.title')} subtitle={t('teamSettings.subtitle', { tenant: tenantName })} />
      <section className="section panel">
        <h2 className="section-title">{t('teamSettings.details')}</h2>
        <dl className="kv">
          <dt>{t('common.id')}</dt>
          <dd>
            <CopyableId value={tenant.tenantId} />
          </dd>
          <dt>{t('teamSettings.yourRole')}</dt>
          <dd>
            <EnumPill group="role" value={tenant.role} />
          </dd>
        </dl>
        {personal ? (
          <p className="small muted">{t('teamSettings.personalHint')}</p>
        ) : (
          <NameForm
            id="tenant-name"
            initial={tenant.name}
            submitLabel={t('common.save')}
            disabled={!can(Permissions.TenantManage)}
            onSubmit={async (name) => {
              await tenancyApi.rename(api, tenant.tenantId, name);
              await reload();
              toast.success(t('teamSettings.renamed'));
            }}
          />
        )}
      </section>

      <section className="section panel" data-testid="create-team">
        <h2 className="section-title">{t('teamSettings.createTitle')}</h2>
        <p className="small muted">{t('teamSettings.createHint')}</p>
        <NameForm
          id="new-team-name"
          initial=""
          submitLabel={t('teamSettings.create')}
          autoFocus={params.get('create') === '1'}
          onSubmit={async (name) => {
            const created = await tenancyApi.create(api, name);
            await selectTenant(created.tenantId);
            toast.success(t('teamSettings.created', { name: created.name }));
            navigate('/team/members');
          }}
        />
      </section>

      {personal ? null : (
        <section className="section panel danger-zone">
          <h2 className="section-title">{t('common.dangerZone')}</h2>
          {can(Permissions.TenantTransfer) ? (
            <div className="danger-row">
              <div>
                <strong>{t('teamSettings.transfer')}</strong>
                <p className="small muted">{t('teamSettings.transferHint')}</p>
              </div>
              <button type="button" className="btn" onClick={() => void openTransfer()}>
                {t('teamSettings.transfer')}
              </button>
            </div>
          ) : null}
          <div className="danger-row">
            <div>
              <strong>{t('teamSettings.leave')}</strong>
              <p className="small muted">{t('teamSettings.leaveHint')}</p>
            </div>
            <button type="button" className="btn btn-danger" onClick={() => setDanger('leave')}>
              {t('teamSettings.leave')}
            </button>
          </div>
          {can(Permissions.TenantDelete) ? (
            <div className="danger-row">
              <div>
                <strong>{t('teamSettings.delete')}</strong>
                <p className="small muted">{t('teamSettings.deleteHint')}</p>
              </div>
              <button type="button" className="btn btn-danger" onClick={() => setDanger('delete')}>
                {t('teamSettings.delete')}
              </button>
            </div>
          ) : null}
        </section>
      )}

      {danger === 'transfer' ? (
        <ConfirmModal
          title={t('teamSettings.transferTitle', { name: tenantName })}
          body={t('teamSettings.transferBody')}
          confirmLabel={t('teamSettings.transfer')}
          danger
          confirmDisabled={!transferTo}
          onClose={() => {
            setDanger(null);
            setTransferTo('');
          }}
          onConfirm={async () => {
            await tenancyApi.transfer(api, tenant.tenantId, transferTo);
            await reload();
            toast.success(t('teamSettings.transferred'));
          }}
        >
          <FormField id="transfer-to" label={t('teamSettings.newOwner')}>
            <select
              id="transfer-to"
              className="select"
              value={transferTo}
              onChange={(e) => setTransferTo(e.target.value)}
            >
              <option value="">{t('teamSettings.chooseMember')}</option>
              {members.map((m) => (
                <option key={m.userId} value={m.userId}>
                  {m.email}
                </option>
              ))}
            </select>
          </FormField>
        </ConfirmModal>
      ) : null}
      {danger === 'leave' ? (
        <ConfirmModal
          title={t('teamSettings.leaveTitle', { name: tenantName })}
          body={t('teamSettings.leaveBody')}
          confirmLabel={t('teamSettings.leave')}
          danger
          onClose={() => setDanger(null)}
          onConfirm={async () => {
            await tenancyApi.leave(api, tenant.tenantId);
            toast.success(t('teamSettings.left', { name: tenantName }));
            signedOut();
          }}
        />
      ) : null}
      {danger === 'delete' ? (
        <ConfirmModal
          title={t('teamSettings.deleteTitle', { name: tenantName })}
          body={t('teamSettings.deleteBody')}
          confirmLabel={t('teamSettings.delete')}
          danger
          confirmDisabled={!password}
          onClose={() => {
            setDanger(null);
            setPassword('');
          }}
          onConfirm={async () => {
            await tenancyApi.remove(api, tenant.tenantId, password);
            toast.success(t('teamSettings.deleted', { name: tenantName }));
            signedOut();
          }}
        >
          <FormField id="delete-tenant-password" label={t('auth.password')}>
            <PasswordInput
              id="delete-tenant-password"
              autoComplete="current-password"
              value={password}
              onChange={(e) => setPassword(e.target.value)}
            />
          </FormField>
        </ConfirmModal>
      ) : null}
    </div>
  );
}
