import { useState, type FormEvent } from 'react';
import { useTranslation } from 'react-i18next';
import { credentialsApi } from '../../api';
import { api } from '../../apiClient';
import { Banner } from '../../components/Banner';
import { ConfirmModal } from '../../components/ConfirmModal';
import { CopyButton } from '../../components/CopyButton';
import { DataTable, EmptyState, type Column } from '../../components/DataTable';
import { ErrorBanner } from '../../components/ErrorBanner';
import { FormField, useServerFieldErrors } from '../../components/FormField';
import { Icon } from '../../components/Icon';
import { JsonViewerModal } from '../../components/JsonViewerModal';
import { Modal } from '../../components/Modal';
import { PageHeader } from '../../components/PageHeader';
import { useAuth } from '../../context/AuthContext';
import { usePageTitle } from '../../context/PageTitleContext';
import { useToast } from '../../context/ToastContext';
import { useServerTable } from '../../hooks/useServerTable';
import { useLocale } from '../../i18n/runtime';
import { formatDate, formatDateTime, formatRelativeTime } from '../../lib/format';
import { Permissions } from '../../lib/permissions';
import type { Credential, CredentialCreated } from '../../types';

const EXPIRY_DAYS = [30, 90, 365, 0];

/** Create an API key credential; the answer's secret key is shown once, here. */
function CreateCredentialModal({ onClose, onCreated }: { onClose: () => void; onCreated: () => void }) {
  const { t } = useTranslation();
  const [name, setName] = useState('');
  const [days, setDays] = useState(90);
  const [touched, setTouched] = useState(false);
  const [busy, setBusy] = useState(false);
  const [error, setError] = useState<unknown>(null);
  const [created, setCreated] = useState<CredentialCreated | null>(null);
  const server = useServerFieldErrors(error);
  const invalid = touched && (!name.trim() || name.trim().length > 100);
  const nameMessage = invalid
    ? t(name.trim() ? 'errors.detail.TooLong' : 'errors.detail.Required', { max: 100 })
    : server('name');

  const submit = async (event: FormEvent) => {
    event.preventDefault();
    setTouched(true);
    if (!name.trim() || name.trim().length > 100) return;
    setBusy(true);
    setError(null);
    try {
      const expiresUtc = days ? new Date(Date.now() + days * 86_400_000).toISOString() : null;
      setCreated(await credentialsApi.create(api, { name: name.trim(), expiresUtc }));
      onCreated();
    } catch (e) {
      setError(e);
    } finally {
      setBusy(false);
    }
  };

  if (created) {
    return (
      <Modal
        title={t('credentials.createdTitle')}
        onClose={onClose}
        blocking
        footer={
          <button type="button" className="btn btn-primary" onClick={onClose} data-autofocus>
            {t('credentials.savedIt')}
          </button>
        }
      >
        <div className="form-stack" data-testid="credential-secret">
          <Banner tone="warning">{t('credentials.secretOnce')}</Banner>
          <FormField id="cred-access" label={t('credentials.accessKey')}>
            <div className="secret-box">
              <code id="cred-access">{created.credential.accessKey}</code>
              <CopyButton value={created.credential.accessKey} />
            </div>
          </FormField>
          <FormField id="cred-secret" label={t('credentials.secretKey')}>
            <div className="secret-box">
              <code id="cred-secret">{created.secretKey}</code>
              <CopyButton value={created.secretKey} />
            </div>
          </FormField>
          <p className="small muted">{t('credentials.usage')}</p>
        </div>
      </Modal>
    );
  }

  return (
    <Modal
      title={t('credentials.createTitle')}
      subtitle={t('credentials.createSubtitle')}
      size="sm"
      onClose={onClose}
      blocking={busy}
      footer={
        <>
          <button type="button" className="btn" onClick={onClose} disabled={busy}>
            {t('common.cancel')}
          </button>
          <button type="submit" form="credential-form" className="btn btn-primary" disabled={busy}>
            {busy ? t('common.saving') : t('credentials.create')}
          </button>
        </>
      }
    >
      <form id="credential-form" className="form-stack" onSubmit={submit} noValidate>
        {error && !server('name') && !server('expiresUtc') ? <ErrorBanner error={error} /> : null}
        <FormField id="cred-name" label={t('credentials.name')} error={nameMessage} hint={t('credentials.nameHint')}>
          <input
            id="cred-name"
            className="input"
            value={name}
            onChange={(e) => setName(e.target.value)}
            onBlur={() => name && setTouched(true)}
            aria-invalid={!!nameMessage}
            aria-describedby="cred-name-msg"
            data-autofocus
          />
        </FormField>
        <FormField id="cred-expiry" label={t('credentials.expires')} error={server('expiresUtc')}>
          <select
            id="cred-expiry"
            className="select"
            value={days}
            onChange={(e) => setDays(Number(e.target.value))}
            aria-describedby="cred-expiry-msg"
          >
            {EXPIRY_DAYS.map((d) => (
              <option key={d} value={d}>
                {d ? t('credentials.expiresInDays', { count: d }) : t('credentials.never')}
              </option>
            ))}
          </select>
        </FormField>
      </form>
    </Modal>
  );
}

/** The caller's API key credentials in the session's tenant (REST_API.md "API key credentials"). */
export function CredentialsPage() {
  const { t } = useTranslation();
  const locale = useLocale();
  const toast = useToast();
  const { can } = useAuth();
  usePageTitle(t('credentials.title'));
  const [creating, setCreating] = useState(false);
  const [revoke, setRevoke] = useState<Credential[] | null>(null);
  const [view, setView] = useState<Credential | null>(null);
  const allowed = can(Permissions.CredentialsOwn);
  const list = useServerTable<Credential>('credentials', [], (query) => credentialsApi.list(api, query));

  const state = (c: Credential) => {
    if (c.revokedUtc) return <span className="pill pill-danger">{t('credentials.revoked')}</span>;
    if (c.expiresUtc && new Date(c.expiresUtc).getTime() <= Date.now())
      return <span className="pill pill-warning">{t('credentials.expired')}</span>;
    return <span className="pill pill-success">{t('credentials.active')}</span>;
  };

  const columns: Column<Credential>[] = [
    {
      id: 'name',
      header: t('credentials.name'),
      sortKey: 'name',
      pinned: true,
      mobile: 'title',
      render: (c) => (
        <div className="cell-stack">
          <div className="cell-title truncate">{c.name}</div>
          <div className="cell-sub mono truncate">{c.accessKey}</div>
        </div>
      ),
    },
    { id: 'state', header: t('common.status'), mobile: 'badge', render: state },
    {
      id: 'secret',
      header: t('credentials.secretKey'),
      className: 'mono nowrap',
      render: (c) => t('credentials.endsWith', { last4: c.secretLast4 }),
    },
    {
      id: 'lastUsed',
      header: t('credentials.lastUsed'),
      sortKey: 'lastUsedUtc',
      mobile: 'meta',
      className: 'nowrap',
      render: (c) =>
        c.lastUsedUtc ? (
          <span title={formatDateTime(locale, c.lastUsedUtc)}>{formatRelativeTime(locale, c.lastUsedUtc)}</span>
        ) : (
          t('credentials.neverUsed')
        ),
    },
    {
      id: 'expires',
      header: t('credentials.expires'),
      sortKey: 'expiresUtc',
      mobile: 'meta',
      className: 'nowrap',
      render: (c) => (c.expiresUtc ? formatDate(locale, c.expiresUtc) : t('credentials.never')),
    },
    {
      id: 'created',
      header: t('common.created'),
      sortKey: 'createdUtc',
      defaultHidden: true,
      className: 'nowrap',
      render: (c) => formatDateTime(locale, c.createdUtc),
    },
  ];

  return (
    <div className="page">
      <PageHeader
        title={t('credentials.title')}
        subtitle={t('credentials.subtitle')}
        actions={
          allowed ? (
            <button type="button" className="btn btn-primary" onClick={() => setCreating(true)}>
              <Icon name="plus" size={16} />
              {t('credentials.create')}
            </button>
          ) : undefined
        }
      />
      <DataTable
        tableId="credentials"
        caption={t('credentials.title')}
        columns={columns}
        rows={list.data?.items ?? []}
        rowKey={(c) => c.id}
        loading={list.loading}
        error={list.error}
        onRetry={list.reload}
        onRefresh={list.reload}
        paging={list.paging}
        onRowClick={setView}
        rowActions={(c) => [
          { label: t('common.view'), icon: 'eye', onSelect: () => setView(c) },
          {
            label: t('credentials.revoke'),
            icon: 'x',
            danger: true,
            separatorBefore: true,
            disabled: !!c.revokedUtc,
            onSelect: () => setRevoke([c]),
          },
        ]}
        selectable
        bulkActions={(selected, done) => (
          <button
            type="button"
            className="btn btn-sm btn-danger"
            disabled={!selected.some((c) => !c.revokedUtc)}
            onClick={() => {
              setRevoke(selected.filter((c) => !c.revokedUtc));
              done();
            }}
          >
            {t('credentials.revoke')}
          </button>
        )}
        empty={
          <EmptyState
            icon="key"
            title={t('credentials.empty')}
            body={t('credentials.emptyBody')}
            action={
              allowed ? (
                <button type="button" className="btn btn-primary" onClick={() => setCreating(true)}>
                  {t('credentials.create')}
                </button>
              ) : undefined
            }
          />
        }
      />
      {creating ? (
        <CreateCredentialModal onClose={() => setCreating(false)} onCreated={() => void list.reload()} />
      ) : null}
      {view ? <JsonViewerModal title={view.name} value={view} onClose={() => setView(null)} /> : null}
      {revoke ? (
        <ConfirmModal
          title={
            revoke.length === 1
              ? t('credentials.revokeTitle', { name: revoke[0].name })
              : t('credentials.revokeManyTitle', { count: revoke.length })
          }
          body={t('credentials.revokeBody')}
          confirmLabel={t('credentials.revoke')}
          danger
          onClose={() => setRevoke(null)}
          onConfirm={async () => {
            const results = await Promise.allSettled(revoke.map((c) => credentialsApi.revoke(api, c.id)));
            const failed = results.filter((r) => r.status === 'rejected').length;
            await list.reload();
            if (failed) toast.error(t('table.bulkPartial', { count: failed }));
            else toast.success(t('credentials.revokedToast', { count: revoke.length }));
          }}
        />
      ) : null}
    </div>
  );
}
