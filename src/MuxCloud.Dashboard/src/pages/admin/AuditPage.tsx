import { useState } from 'react';
import { useTranslation } from 'react-i18next';
import { auditApi } from '../../api';
import { api } from '../../apiClient';
import { ConfirmModal } from '../../components/ConfirmModal';
import { DataTable, EmptyState, type Column } from '../../components/DataTable';
import { Icon } from '../../components/Icon';
import { JsonViewerModal } from '../../components/JsonViewerModal';
import { EnumLabel, EnumPill } from '../../components/Label';
import { PageHeader } from '../../components/PageHeader';
import { useAuth } from '../../context/AuthContext';
import { usePageTitle } from '../../context/PageTitleContext';
import { useToast } from '../../context/ToastContext';
import { useServerTable } from '../../hooks/useServerTable';
import { useLocale } from '../../i18n/runtime';
import { formatDateTime, formatRelativeTime } from '../../lib/format';
import { labelKey, labelValues } from '../../lib/labels';
import { localInputToUtc } from '../../lib/listQuery';
import { Permissions } from '../../lib/permissions';
import type { AuditRecord } from '../../types';
import { AuditDetailModal } from './AuditDetailModal';

const FILTERS = ['eventType', 'result', 'userId', 'sourceIp', 'fromUtc', 'toUtc', 'tenantId'];
const ID_EXAMPLE = { user: 'usr_', tenant: 'ten_' };

/**
 * The session tenant's audit records (REST_API.md "Audit"): `audit.read` to list and view, `audit.delete` to delete.
 * A system administrator sees every tenant and may narrow to one. Filters, page, and sort live in the URL.
 */
export function AuditPage() {
  const { t } = useTranslation();
  const locale = useLocale();
  const toast = useToast();
  const { can, user } = useAuth();
  usePageTitle(t('audit.title'));
  const deletes = can(Permissions.AuditDelete) || !!user?.isAdmin;
  const system = !!user?.isAdmin;
  const [view, setView] = useState<AuditRecord | null>(null);
  const [json, setJson] = useState<AuditRecord | null>(null);
  const [remove, setRemove] = useState<AuditRecord[] | null>(null);
  const [removeMatching, setRemoveMatching] = useState(false);
  const list = useServerTable<AuditRecord>('audit', FILTERS, (query) => auditApi.list(api, query));
  const { table } = list;
  const f = table.filters;

  const eventName = (value: string) => {
    const key = labelKey('auditEvent', value);
    return key ? t(key) : value;
  };

  const columns: Column<AuditRecord>[] = [
    {
      id: 'when',
      mobile: 'meta',
      header: t('audit.colWhen'),
      sortKey: 'createdUtc',
      pinned: true,
      className: 'nowrap',
      render: (r) => (
        <span title={formatDateTime(locale, r.createdUtc)}>{formatRelativeTime(locale, r.createdUtc)}</span>
      ),
    },
    {
      id: 'event',
      mobile: 'title',
      header: t('audit.colEvent'),
      sortKey: 'eventType',
      pinned: true,
      render: (r) => (
        <div className="cell-stack">
          <div className="cell-title">
            <EnumLabel group="auditEvent" value={r.eventType} />
          </div>
          <div className="cell-sub mono">{r.eventType}</div>
        </div>
      ),
    },
    {
      id: 'result',
      mobile: 'badge',
      header: t('audit.colResult'),
      sortKey: 'result',
      render: (r) => <EnumPill group="auditResult" value={r.result} />,
    },
    { id: 'principal', mobile: 'meta', header: t('audit.colPrincipal'), render: (r) => r.principal ?? r.userId ?? '' },
    {
      id: 'source',
      header: t('audit.colSource'),
      sortKey: 'sourceIp',
      className: 'mono nowrap',
      render: (r) => r.sourceIp ?? '',
    },
    { id: 'reason', header: t('audit.reason'), defaultHidden: true, render: (r) => r.reason ?? '' },
    {
      id: 'tenant',
      header: t('adminCredentials.tenant'),
      defaultHidden: !system,
      className: 'mono nowrap',
      render: (r) => r.tenantId ?? '',
    },
  ];

  const matching = Object.fromEntries(
    FILTERS.filter((k) => f[k]).map((k) => [k, k === 'fromUtc' || k === 'toUtc' ? localInputToUtc(f[k]) : f[k]]),
  );
  const filterLines = FILTERS.filter((k) => f[k]).map((k) =>
    t('audit.filterLine', {
      name: t('audit.filter.' + k),
      value:
        k === 'fromUtc' || k === 'toUtc'
          ? formatDateTime(locale, localInputToUtc(f[k]) ?? '')
          : k === 'eventType'
            ? eventName(f[k])
            : f[k],
    }),
  );

  return (
    <div className="page">
      <PageHeader title={t('audit.title')} subtitle={t('audit.subtitle')} />
      <DataTable
        tableId="audit"
        caption={t('audit.title')}
        columns={columns}
        rows={list.data?.items ?? []}
        rowKey={(r) => r.id}
        loading={list.loading}
        error={list.error}
        onRetry={list.reload}
        onRefresh={list.reload}
        paging={list.paging}
        onRowClick={setView}
        toolbarExtra={
          deletes ? (
            <button
              type="button"
              className="btn btn-sm"
              onClick={() => setRemoveMatching(true)}
              disabled={!table.filtered || !list.data?.totalCount}
              title={table.filtered ? undefined : t('audit.deleteNeedsFilter')}
            >
              <Icon name="trash" size={15} />
              {t('audit.deleteMatching')}
            </button>
          ) : undefined
        }
        rowActions={(r) => [
          { label: t('common.view'), icon: 'eye', onSelect: () => setView(r) },
          { label: t('common.viewJson'), icon: 'braces', onSelect: () => setJson(r) },
          {
            label: t('common.delete'),
            icon: 'trash',
            danger: true,
            separatorBefore: true,
            disabled: !deletes,
            onSelect: () => setRemove([r]),
          },
        ]}
        selectable={deletes}
        bulkActions={(selected, done) => (
          <button
            type="button"
            className="btn btn-sm btn-danger"
            onClick={() => {
              setRemove(selected);
              done();
            }}
          >
            <Icon name="trash" size={14} />
            {t('common.delete')}
          </button>
        )}
        filters={
          <>
            <div className="field">
              <label htmlFor="a-type">{t('audit.filter.eventType')}</label>
              <select
                id="a-type"
                className="select"
                value={f.eventType}
                onChange={(e) => table.setFilter('eventType', e.target.value)}
              >
                <option value="">{t('common.any')}</option>
                {labelValues('auditEvent').map((v) => (
                  <option key={v} value={v}>
                    {eventName(v)}
                  </option>
                ))}
              </select>
            </div>
            <div className="field">
              <label htmlFor="a-result">{t('audit.filter.result')}</label>
              <select
                id="a-result"
                className="select"
                value={f.result}
                onChange={(e) => table.setFilter('result', e.target.value)}
              >
                <option value="">{t('common.any')}</option>
                {labelValues('auditResult').map((v) => (
                  <option key={v} value={v}>
                    {t('labels.auditResult.' + v)}
                  </option>
                ))}
              </select>
            </div>
            <div className="field">
              <label htmlFor="a-user">{t('audit.filter.userId')}</label>
              <input
                id="a-user"
                className="input mono"
                placeholder={ID_EXAMPLE.user}
                value={f.userId}
                onChange={(e) => table.setFilter('userId', e.target.value.trim())}
              />
            </div>
            <div className="field">
              <label htmlFor="a-ip">{t('audit.filter.sourceIp')}</label>
              <input
                id="a-ip"
                className="input mono"
                value={f.sourceIp}
                onChange={(e) => table.setFilter('sourceIp', e.target.value.trim())}
              />
            </div>
            {system ? (
              <div className="field">
                <label htmlFor="a-tenant">{t('audit.filter.tenantId')}</label>
                <input
                  id="a-tenant"
                  className="input mono"
                  placeholder={ID_EXAMPLE.tenant}
                  value={f.tenantId}
                  onChange={(e) => table.setFilter('tenantId', e.target.value.trim())}
                />
              </div>
            ) : null}
            <div className="field">
              <label htmlFor="a-from">{t('audit.filter.fromUtc')}</label>
              <input
                id="a-from"
                className="input"
                type="datetime-local"
                value={f.fromUtc}
                onChange={(e) => table.setFilter('fromUtc', e.target.value)}
              />
            </div>
            <div className="field">
              <label htmlFor="a-to">{t('audit.filter.toUtc')}</label>
              <input
                id="a-to"
                className="input"
                type="datetime-local"
                value={f.toUtc}
                onChange={(e) => table.setFilter('toUtc', e.target.value)}
              />
            </div>
            <button type="button" className="btn btn-sm" onClick={table.clearFilters} disabled={!table.filtered}>
              {t('common.clear')}
            </button>
          </>
        }
        empty={<EmptyState icon="shield" title={table.filtered ? t('audit.emptyFiltered') : t('audit.empty')} />}
      />
      {view ? (
        <AuditDetailModal
          record={view}
          onClose={() => setView(null)}
          onJson={() => {
            setJson(view);
            setView(null);
          }}
        />
      ) : null}
      {json ? <JsonViewerModal title={eventName(json.eventType)} value={json} onClose={() => setJson(null)} /> : null}
      {remove ? (
        <ConfirmModal
          title={t('audit.deleteTitle', { count: remove.length })}
          body={t('audit.deleteBody')}
          confirmLabel={t('common.delete')}
          danger
          onClose={() => setRemove(null)}
          onConfirm={async () => {
            const results = await Promise.allSettled(remove.map((r) => auditApi.remove(api, r.id)));
            const failed = results.filter((r) => r.status === 'rejected').length;
            await list.reload();
            if (failed) toast.error(t('table.bulkPartial', { count: failed }));
            else toast.success(t('table.bulkDone', { count: remove.length }));
          }}
        />
      ) : null}
      {removeMatching ? (
        <ConfirmModal
          title={t('audit.deleteMatchingTitle', { count: list.data?.totalCount ?? 0 })}
          body={
            <>
              <p>{t('audit.deleteMatchingBody')}</p>
              <ul>
                {filterLines.map((line) => (
                  <li key={line}>{line}</li>
                ))}
              </ul>
            </>
          }
          confirmLabel={t('common.delete')}
          danger
          onClose={() => setRemoveMatching(false)}
          onConfirm={async () => {
            const result = await auditApi.removeMatching(api, matching);
            toast.success(t('audit.deletedCount', { count: result?.deletedCount ?? 0 }));
            await list.reload();
          }}
        />
      ) : null}
    </div>
  );
}
