import { useCallback, useEffect, useState } from 'react';
import { useTranslation } from 'react-i18next';
import { requestHistoryApi } from '../../api';
import { api } from '../../apiClient';
import { ActivityChart, ChartHeader } from '../../components/ActivityChart';
import { MethodBadge, StatusCodeBadge } from '../../components/Badges';
import { ConfirmModal } from '../../components/ConfirmModal';
import { DataTable, EmptyState, type Column } from '../../components/DataTable';
import { Icon } from '../../components/Icon';
import { JsonViewerModal } from '../../components/JsonViewerModal';
import { Kpi } from '../../components/Kpi';
import { PageHeader } from '../../components/PageHeader';
import { useAuth } from '../../context/AuthContext';
import { usePageTitle } from '../../context/PageTitleContext';
import { useToast } from '../../context/ToastContext';
import { useServerTable } from '../../hooks/useServerTable';
import { useLocale } from '../../i18n/runtime';
import { rangeToParams, type RangeId } from '../../lib/activityRange';
import {
  formatBytes,
  formatDateTime,
  formatDuration,
  formatList,
  formatNumber,
  formatPercent,
  formatRelativeTime,
} from '../../lib/format';
import { localInputToUtc } from '../../lib/listQuery';
import { Permissions } from '../../lib/permissions';
import type { RequestHistoryEntry, RequestHistorySummary } from '../../types';
import { RequestDetailsModal } from './RequestDetailsModal';

const METHODS = ['GET', 'POST', 'PUT', 'PATCH', 'DELETE', 'HEAD'];
const FILTERS = ['method', 'statusCode', 'pathContains', 'userId', 'fromUtc', 'toUtc'];
const EXAMPLES = { status: '500', path: '/v3.0/api/', user: 'usr_' };

function toLocalInput(iso: string | null): string {
  if (!iso) return '';
  const d = new Date(iso);
  if (Number.isNaN(d.getTime())) return '';
  const pad = (n: number) => String(n).padStart(2, '0');
  return (
    d.getFullYear() +
    '-' +
    pad(d.getMonth() + 1) +
    '-' +
    pad(d.getDate()) +
    'T' +
    pad(d.getHours()) +
    ':' +
    pad(d.getMinutes())
  );
}

export function RequestHistoryPage() {
  const { t } = useTranslation();
  const locale = useLocale();
  const toast = useToast();
  const { can, user } = useAuth();
  usePageTitle(t('requests.title'));
  const deletes = can(Permissions.RequestsDelete) || !!user?.isAdmin;
  const [rangeId, setRangeId] = useState<RangeId>('day');
  const [rangeParams, setRangeParams] = useState(() => rangeToParams('day'));
  const [summary, setSummary] = useState<RequestHistorySummary | null>(null);
  const [summaryError, setSummaryError] = useState<unknown>(null);
  const [view, setView] = useState<RequestHistoryEntry | null>(null);
  const [json, setJson] = useState<RequestHistoryEntry | null>(null);
  const [remove, setRemove] = useState<RequestHistoryEntry | null>(null);
  const [removeMatching, setRemoveMatching] = useState(false);
  const [removeMany, setRemoveMany] = useState<RequestHistoryEntry[] | null>(null);

  // Filters, page, and sort live in the URL. Links from the overview carry fromUtc and toUtc as ISO timestamps.
  const { table, data, loading, error, reload, paging } = useServerTable<RequestHistoryEntry>(
    'requests',
    FILTERS,
    (query) => {
      const code = String(query.statusCode ?? '');
      return requestHistoryApi.list(api, { ...query, statusCode: /^\d{3}$/.test(code) ? Number(code) : undefined });
    },
  );
  const f = table.filters;
  const from = f.fromUtc.endsWith('Z') ? toLocalInput(f.fromUtc) : f.fromUtc;
  const to = f.toUtc.endsWith('Z') ? toLocalInput(f.toUtc) : f.toUtc;
  const statusCode = /^\d{3}$/.test(f.statusCode.trim()) ? Number(f.statusCode.trim()) : undefined;
  const filters = {
    method: f.method || undefined,
    statusCode,
    pathContains: f.pathContains.trim() || undefined,
    userId: f.userId.trim() || undefined,
    fromUtc: f.fromUtc.endsWith('Z') ? f.fromUtc : localInputToUtc(f.fromUtc),
    toUtc: f.toUtc.endsWith('Z') ? f.toUtc : localInputToUtc(f.toUtc),
  };

  const loadSummary = useCallback(async (id: RangeId) => {
    const p = rangeToParams(id);
    setRangeParams(p);
    setSummaryError(null);
    try {
      setSummary(await requestHistoryApi.summary(api, p.fromUtc, p.toUtc, p.bucketMinutes));
    } catch (e) {
      setSummary(null);
      setSummaryError(e);
    }
  }, []);

  useEffect(() => {
    void loadSummary(rangeId);
  }, [rangeId, loadSummary]);

  // Each filter as one localized phrase ("Status code is 500"), joined with the locale's list format.
  const filterText = () => {
    const parts: string[] = [];
    const line = (name: string, value: string | number) => t('audit.filterLine', { name, value });
    if (filters.method) parts.push(line(t('requests.method'), filters.method));
    if (filters.statusCode) parts.push(line(t('requests.statusCode'), filters.statusCode));
    if (filters.pathContains) parts.push(line(t('requests.pathContains'), filters.pathContains));
    if (filters.userId) parts.push(line(t('requests.userId'), filters.userId));
    if (filters.fromUtc) parts.push(line(t('requests.from'), formatDateTime(locale, filters.fromUtc)));
    if (filters.toUtc) parts.push(line(t('requests.to'), formatDateTime(locale, filters.toUtc)));
    return parts;
  };

  const anyFilter = filterText().length > 0;
  const total = summary?.totalCount ?? 0;

  const columns: Column<RequestHistoryEntry>[] = [
    {
      id: 'when',
      mobile: 'meta',
      header: t('requests.colWhen'),
      sortKey: 'createdUtc',
      pinned: true,
      className: 'nowrap',
      render: (r) => (
        <span title={formatDateTime(locale, r.createdUtc)}>{formatRelativeTime(locale, r.createdUtc)}</span>
      ),
    },
    {
      id: 'method',
      mobile: 'badge',
      header: t('requests.colMethod'),
      pinned: true,
      render: (r) => <MethodBadge method={r.method} />,
    },
    {
      id: 'path',
      mobile: 'title',
      header: t('requests.colPath'),
      sortKey: 'path',
      pinned: true,
      render: (r) => (
        <span className="mono truncate" title={r.path}>
          {r.pathTemplate && r.isRelay ? r.pathTemplate : r.path}
        </span>
      ),
    },
    {
      id: 'status',
      mobile: 'badge',
      header: t('requests.colStatus'),
      sortKey: 'statusCode',
      render: (r) => <StatusCodeBadge code={r.statusCode} />,
    },
    {
      id: 'duration',
      mobile: 'meta',
      header: t('requests.colDuration'),
      sortKey: 'durationMs',
      className: 'num',
      render: (r) => formatDuration(locale, r.durationMs),
    },
    { id: 'user', header: t('requests.colUser'), className: 'mono nowrap', render: (r) => r.userId ?? '' },
    {
      id: 'size',
      header: t('requests.colSize'),
      className: 'num',
      defaultHidden: true,
      render: (r) => formatBytes(locale, r.responseBytes ?? 0),
    },
    {
      id: 'relay',
      header: t('requests.colRelay'),
      render: (r) => (r.isRelay ? <span className="pill pill-info">{t('requests.relay')}</span> : ''),
    },
  ];

  return (
    <div className="page">
      <PageHeader title={t('requests.title')} subtitle={t('requests.subtitle')} />
      <div className="kpis">
        <Kpi label={t('requests.kpiTotal')} value={formatNumber(locale, total)} />
        <Kpi
          label={t('requests.kpiFailures')}
          value={formatNumber(locale, summary?.totalFailure ?? 0)}
          tone={summary?.totalFailure ? 'danger' : undefined}
        />
        <Kpi
          label={t('requests.kpiSuccessRate')}
          value={total ? formatPercent(locale, (summary?.totalSuccess ?? 0) / total) : '-'}
        />
        <Kpi label={t('requests.kpiAvgDuration')} value={formatDuration(locale, summary?.averageDurationMs ?? 0)} />
      </div>
      <section className="section panel">
        <ChartHeader rangeId={rangeId} onRange={setRangeId} onRefresh={() => void loadSummary(rangeId)} />
        {summaryError ? <p className="small muted">{t('requests.unavailable')}</p> : null}
        <ActivityChart
          height={400}
          summary={summary}
          params={rangeParams}
          rangeId={rangeId}
          onBucketClick={(b) => {
            table.setFilter('fromUtc', toLocalInput(b.bucketStartUtc));
            table.setFilter('toUtc', toLocalInput(b.bucketEndUtc));
          }}
        />
      </section>
      <DataTable
        tableId="requests"
        caption={t('requests.title')}
        columns={columns}
        rows={data?.items ?? []}
        rowKey={(r) => r.id}
        loading={loading}
        error={error}
        onRetry={reload}
        onRefresh={reload}
        paging={paging}
        onRowClick={setView}
        toolbarExtra={
          <button
            type="button"
            className="btn btn-sm"
            onClick={() => setRemoveMatching(true)}
            disabled={!deletes || !data?.totalCount}
          >
            <Icon name="trash" size={15} />
            {t('requests.deleteMatching')}
          </button>
        }
        rowActions={(r) => [
          { label: t('common.view'), icon: 'eye', onSelect: () => setView(r) },
          { label: t('common.viewJson'), icon: 'braces', onSelect: () => setJson(r) },
          {
            label: t('requests.deleteEntry'),
            icon: 'trash',
            danger: true,
            separatorBefore: true,
            disabled: !deletes,
            onSelect: () => setRemove(r),
          },
        ]}
        selectable={deletes}
        bulkActions={(selected, done) => (
          <button
            type="button"
            className="btn btn-sm btn-danger"
            onClick={() => {
              setRemoveMany(selected);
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
              <label htmlFor="rh-method">{t('requests.method')}</label>
              <select
                id="rh-method"
                className="select"
                value={f.method}
                onChange={(e) => table.setFilter('method', e.target.value)}
              >
                <option value="">{t('common.any')}</option>
                {METHODS.map((m) => (
                  <option key={m} value={m}>
                    {m}
                  </option>
                ))}
              </select>
            </div>
            <div className="field" style={{ minWidth: 110 }}>
              <label htmlFor="rh-status">{t('requests.statusCode')}</label>
              <input
                id="rh-status"
                className="input"
                style={{ minWidth: 90 }}
                inputMode="numeric"
                placeholder={EXAMPLES.status}
                value={f.statusCode}
                onChange={(e) => table.setFilter('statusCode', e.target.value.trim())}
              />
            </div>
            <div className="field">
              <label htmlFor="rh-path">{t('requests.pathContains')}</label>
              <input
                id="rh-path"
                className="input"
                placeholder={EXAMPLES.path}
                value={f.pathContains}
                onChange={(e) => table.setFilter('pathContains', e.target.value)}
              />
            </div>
            <div className="field">
              <label htmlFor="rh-user">{t('requests.userId')}</label>
              <input
                id="rh-user"
                className="input"
                placeholder={EXAMPLES.user}
                value={f.userId}
                onChange={(e) => table.setFilter('userId', e.target.value.trim())}
              />
            </div>
            <div className="field">
              <label htmlFor="rh-from">{t('requests.from')}</label>
              <input
                id="rh-from"
                className="input"
                type="datetime-local"
                value={from}
                onChange={(e) => table.setFilter('fromUtc', e.target.value)}
              />
            </div>
            <div className="field">
              <label htmlFor="rh-to">{t('requests.to')}</label>
              <input
                id="rh-to"
                className="input"
                type="datetime-local"
                value={to}
                onChange={(e) => table.setFilter('toUtc', e.target.value)}
              />
            </div>
            <button type="button" className="btn btn-sm" onClick={table.clearFilters} disabled={!table.filtered}>
              {t('common.clear')}
            </button>
          </>
        }
        empty={
          anyFilter ? (
            <EmptyState title={t('requests.emptyFiltered')} />
          ) : (
            <EmptyState title={t('requests.emptyRetained')} />
          )
        }
      />
      {view ? <RequestDetailsModal entry={view} onClose={() => setView(null)} /> : null}
      {json ? <JsonViewerModal value={json} onClose={() => setJson(null)} /> : null}
      {remove ? (
        <ConfirmModal
          title={t('requests.deleteEntryTitle')}
          body={t('requests.deleteEntryBody')}
          confirmLabel={t('common.delete')}
          danger
          onClose={() => setRemove(null)}
          onConfirm={async () => {
            await requestHistoryApi.remove(api, remove.id);
            await reload();
          }}
        />
      ) : null}
      {removeMany ? (
        <ConfirmModal
          title={t('requests.deleteManyTitle', { count: removeMany.length })}
          body={t('requests.deleteEntryBody')}
          confirmLabel={t('common.delete')}
          danger
          onClose={() => setRemoveMany(null)}
          onConfirm={async () => {
            const results = await Promise.allSettled(removeMany.map((r) => requestHistoryApi.remove(api, r.id)));
            const failed = results.filter((r) => r.status === 'rejected').length;
            await reload();
            if (failed) toast.error(t('table.bulkPartial', { count: failed }));
            else toast.success(t('table.bulkDone', { count: removeMany.length }));
          }}
        />
      ) : null}
      {removeMatching ? (
        <ConfirmModal
          title={t('requests.deleteMatchingTitle', { count: data?.totalCount ?? 0 })}
          body={
            anyFilter
              ? t('requests.deleteMatchingBody', { filters: formatList(locale, filterText()) })
              : t('requests.deleteMatchingNoFilter')
          }
          confirmLabel={t('common.delete')}
          danger
          onClose={() => setRemoveMatching(false)}
          onConfirm={async () => {
            const result = await requestHistoryApi.removeMatching(api, filters);
            toast.success(t('requests.deletedCount', { count: result?.deletedCount ?? 0 }));
            await reload();
            await loadSummary(rangeId);
          }}
        />
      ) : null}
    </div>
  );
}
