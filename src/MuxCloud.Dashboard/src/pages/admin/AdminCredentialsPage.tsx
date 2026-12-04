import { useState } from 'react';
import { useTranslation } from 'react-i18next';
import { credentialsApi } from '../../api';
import { api } from '../../apiClient';
import { ConfirmModal } from '../../components/ConfirmModal';
import { DataTable, EmptyState, type Column } from '../../components/DataTable';
import { JsonViewerModal } from '../../components/JsonViewerModal';
import { PageHeader } from '../../components/PageHeader';
import { usePageTitle } from '../../context/PageTitleContext';
import { useToast } from '../../context/ToastContext';
import { useServerTable } from '../../hooks/useServerTable';
import { useLocale } from '../../i18n/runtime';
import { formatDate, formatDateTime, formatRelativeTime } from '../../lib/format';
import type { Credential } from '../../types';

const ID_EXAMPLE = { tenant: 'ten_', user: 'usr_' };

/** Every tenant's API key credentials, for system administrators (GET /v3.0/api/admin/credentials). */
export function AdminCredentialsPage() {
  const { t } = useTranslation();
  const locale = useLocale();
  const toast = useToast();
  usePageTitle(t('adminCredentials.title'));
  const [view, setView] = useState<Credential | null>(null);
  const [revoke, setRevoke] = useState<Credential | null>(null);
  const list = useServerTable<Credential>('admin-credentials', ['tenantId', 'userId', 'includeRevoked'], (query) =>
    credentialsApi.adminList(api, query),
  );
  const { table } = list;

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
    {
      id: 'state',
      header: t('common.status'),
      mobile: 'badge',
      render: (c) =>
        c.revokedUtc ? (
          <span className="pill pill-danger">{t('credentials.revoked')}</span>
        ) : (
          <span className="pill pill-success">{t('credentials.active')}</span>
        ),
    },
    {
      id: 'tenant',
      header: t('adminCredentials.tenant'),
      mobile: 'meta',
      className: 'mono nowrap',
      render: (c) => c.tenantId,
    },
    { id: 'user', header: t('requests.userId'), className: 'mono nowrap', render: (c) => c.userId },
    {
      id: 'lastUsed',
      header: t('credentials.lastUsed'),
      sortKey: 'lastUsedUtc',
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
      defaultHidden: true,
      className: 'nowrap',
      render: (c) => (c.expiresUtc ? formatDate(locale, c.expiresUtc) : t('credentials.never')),
    },
    {
      id: 'created',
      header: t('common.created'),
      sortKey: 'createdUtc',
      className: 'nowrap',
      render: (c) => formatDateTime(locale, c.createdUtc),
    },
  ];

  return (
    <div className="page">
      <PageHeader title={t('adminCredentials.title')} subtitle={t('adminCredentials.subtitle')} />
      <DataTable
        tableId="admin-credentials"
        caption={t('adminCredentials.title')}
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
            onSelect: () => setRevoke(c),
          },
        ]}
        filters={
          <>
            <div className="field">
              <label htmlFor="ac-tenant">{t('adminCredentials.tenant')}</label>
              <input
                id="ac-tenant"
                className="input mono"
                placeholder={ID_EXAMPLE.tenant}
                value={table.filters.tenantId}
                onChange={(e) => table.setFilter('tenantId', e.target.value.trim())}
              />
            </div>
            <div className="field">
              <label htmlFor="ac-user">{t('requests.userId')}</label>
              <input
                id="ac-user"
                className="input mono"
                placeholder={ID_EXAMPLE.user}
                value={table.filters.userId}
                onChange={(e) => table.setFilter('userId', e.target.value.trim())}
              />
            </div>
            <label className="checkbox" style={{ alignSelf: 'center', marginTop: 18 }}>
              <input
                type="checkbox"
                checked={table.filters.includeRevoked === 'true'}
                onChange={(e) => table.setFilter('includeRevoked', e.target.checked ? 'true' : '')}
              />
              <span>{t('adminCredentials.includeRevoked')}</span>
            </label>
          </>
        }
        empty={<EmptyState icon="key" title={t('adminCredentials.empty')} />}
      />
      {view ? <JsonViewerModal title={view.name} value={view} onClose={() => setView(null)} /> : null}
      {revoke ? (
        <ConfirmModal
          title={t('credentials.revokeTitle', { name: revoke.name })}
          body={t('credentials.revokeBody')}
          confirmLabel={t('credentials.revoke')}
          danger
          onClose={() => setRevoke(null)}
          onConfirm={async () => {
            await credentialsApi.adminRevoke(api, revoke.id);
            toast.success(t('credentials.revokedToast', { count: 1 }));
            await list.reload();
          }}
        />
      ) : null}
    </div>
  );
}
