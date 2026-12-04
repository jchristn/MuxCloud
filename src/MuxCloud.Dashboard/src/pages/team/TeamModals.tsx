import { useState, type FormEvent } from 'react';
import { useTranslation } from 'react-i18next';
import { tenancyApi } from '../../api';
import { api } from '../../apiClient';
import { ErrorBanner } from '../../components/ErrorBanner';
import { FormField, useServerFieldErrors } from '../../components/FormField';
import { Modal } from '../../components/Modal';
import { emailError } from '../auth/validation';
import { INVITABLE_ROLES, TENANT_ROLES } from '../../lib/permissions';
import type { Invitation, Member, RoleName } from '../../types';

function FormFooter({
  form,
  busy,
  label,
  onClose,
}: {
  form: string;
  busy: boolean;
  label: string;
  onClose: () => void;
}) {
  const { t } = useTranslation();
  return (
    <>
      <button type="button" className="btn" onClick={onClose} disabled={busy}>
        {t('common.cancel')}
      </button>
      <button type="submit" form={form} className="btn btn-primary" disabled={busy}>
        {busy ? t('common.saving') : label}
      </button>
    </>
  );
}

/** Invite someone to the session's tenant by email, with a role. */
export function InviteModal({
  tenantId,
  onClose,
  onInvited,
}: {
  tenantId: string;
  onClose: () => void;
  onInvited: (invitation: Invitation) => void;
}) {
  const { t } = useTranslation();
  const [email, setEmail] = useState('');
  const [role, setRole] = useState<RoleName>('member');
  const [touched, setTouched] = useState(false);
  const [busy, setBusy] = useState(false);
  const [error, setError] = useState<unknown>(null);
  const server = useServerFieldErrors(error);
  const clientKey = touched ? emailError(email) : null;
  const clientError = clientKey ? t(clientKey) : null;
  const emailMessage = clientError ?? server('email');

  const submit = async (event: FormEvent) => {
    event.preventDefault();
    setTouched(true);
    if (emailError(email)) return;
    setBusy(true);
    setError(null);
    try {
      onInvited(await tenancyApi.invite(api, tenantId, { email: email.trim(), role }));
      onClose();
    } catch (e) {
      setError(e);
      setBusy(false);
    }
  };

  return (
    <Modal
      title={t('team.inviteTitle')}
      subtitle={t('team.inviteSubtitle')}
      size="sm"
      onClose={onClose}
      blocking={busy}
      footer={<FormFooter form="invite-form" busy={busy} label={t('team.sendInvite')} onClose={onClose} />}
    >
      <form id="invite-form" className="form-stack" onSubmit={submit} noValidate>
        {error && !server('email') && !server('role') ? <ErrorBanner error={error} /> : null}
        <FormField id="invite-email" label={t('common.email')} error={emailMessage}>
          <input
            id="invite-email"
            className="input"
            type="email"
            autoComplete="off"
            value={email}
            onChange={(e) => setEmail(e.target.value)}
            onBlur={() => email && setTouched(true)}
            aria-invalid={!!emailMessage}
            aria-describedby="invite-email-msg"
            data-autofocus
          />
        </FormField>
        <FormField id="invite-role" label={t('team.role')} error={server('role')} hint={t('team.roleHint')}>
          <select
            id="invite-role"
            className="select"
            value={role}
            onChange={(e) => setRole(e.target.value as RoleName)}
            aria-describedby="invite-role-msg"
          >
            {INVITABLE_ROLES.map((r) => (
              <option key={r} value={r}>
                {t('labels.role.' + r)}
              </option>
            ))}
          </select>
        </FormField>
      </form>
    </Modal>
  );
}

/** Change a member's role. Owner is offered only to callers who may transfer ownership. */
export function RoleModal({
  tenantId,
  member,
  canTransfer,
  onClose,
  onSaved,
}: {
  tenantId: string;
  member: Member;
  canTransfer: boolean;
  onClose: () => void;
  onSaved: (member: Member) => void;
}) {
  const { t } = useTranslation();
  const [role, setRole] = useState<RoleName>((member.role as RoleName) ?? 'member');
  const [busy, setBusy] = useState(false);
  const [error, setError] = useState<unknown>(null);
  const server = useServerFieldErrors(error);
  const roles = TENANT_ROLES.filter(
    (r) => canTransfer || (r !== 'owner' && member.role !== 'owner') || r === member.role,
  );

  const submit = async (event: FormEvent) => {
    event.preventDefault();
    setBusy(true);
    setError(null);
    try {
      onSaved(await tenancyApi.setRole(api, tenantId, member.userId, role));
      onClose();
    } catch (e) {
      setError(e);
      setBusy(false);
    }
  };

  return (
    <Modal
      title={t('team.changeRoleTitle')}
      subtitle={member.email}
      size="sm"
      onClose={onClose}
      blocking={busy}
      footer={<FormFooter form="role-form" busy={busy} label={t('common.save')} onClose={onClose} />}
    >
      <form id="role-form" className="form-stack" onSubmit={submit}>
        {error && !server('role') ? <ErrorBanner error={error} /> : null}
        <FormField id="member-role" label={t('team.role')} error={server('role')} hint={t('team.roleHint')}>
          <select
            id="member-role"
            className="select"
            value={role}
            onChange={(e) => setRole(e.target.value as RoleName)}
            aria-describedby="member-role-msg"
            data-autofocus
          >
            {roles.map((r) => (
              <option key={r} value={r}>
                {t('labels.role.' + r)}
              </option>
            ))}
          </select>
        </FormField>
      </form>
    </Modal>
  );
}

/** A member's effective permissions in the tenant (read only). */
export function MemberPermissionsModal({
  tenantId,
  member,
  onClose,
}: {
  tenantId: string;
  member: Member;
  onClose: () => void;
}) {
  const { t } = useTranslation();
  const [permissions, setPermissions] = useState<string[] | null>(null);
  const [error, setError] = useState<unknown>(null);
  const [started, setStarted] = useState(false);

  const load = async () => {
    setError(null);
    try {
      setPermissions((await tenancyApi.memberPermissions(api, tenantId, member.userId)).permissions);
    } catch (e) {
      setError(e);
    }
  };
  if (!started) {
    setStarted(true);
    void load();
  }

  return (
    <Modal
      title={t('team.permissionsTitle')}
      subtitle={member.email}
      onClose={onClose}
      footer={
        <button type="button" className="btn" onClick={onClose} data-autofocus>
          {t('common.close')}
        </button>
      }
    >
      {error ? <ErrorBanner error={error} onRetry={() => void load()} /> : null}
      {permissions === null && !error ? <span className="spinner" aria-hidden="true" /> : null}
      {permissions ? (
        <ul className="chips" aria-label={t('team.permissionsTitle')}>
          {permissions.map((p) => (
            <li key={p} className="chip">
              {p}
            </li>
          ))}
        </ul>
      ) : null}
    </Modal>
  );
}
