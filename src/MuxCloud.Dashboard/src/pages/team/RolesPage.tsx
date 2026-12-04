import { useTranslation } from 'react-i18next';
import { tenancyApi } from '../../api';
import { api } from '../../apiClient';
import { DataTable, EmptyState, type Column } from '../../components/DataTable';
import { EnumLabel } from '../../components/Label';
import { PageHeader } from '../../components/PageHeader';
import { useAuth } from '../../context/AuthContext';
import { usePageTitle } from '../../context/PageTitleContext';
import { useServerTable } from '../../hooks/useServerTable';
import { labelKey } from '../../lib/labels';
import type { Role } from '../../types';

/** The built-in roles and what each allows (GET /v3.0/api/roles), with the caller's own role marked. */
export function RolesPage() {
  const { t } = useTranslation();
  const { tenant } = useAuth();
  usePageTitle(t('roles.title'));
  const roles = useServerTable<Role>('roles', [], (query) => tenancyApi.roles(api, query));

  const description = (r: Role) => {
    const key = labelKey('role', r.name);
    return key ? t(key + 'Description') : (r.description ?? '');
  };

  const columns: Column<Role>[] = [
    {
      id: 'name',
      header: t('roles.colRole'),
      sortKey: 'name',
      pinned: true,
      mobile: 'title',
      render: (r) => (
        <div className="cell-stack">
          <div className="cell-title">
            <EnumLabel group="role" value={r.name} />
            {r.name === tenant?.role ? <span className="pill pill-accent">{t('roles.yours')}</span> : null}
          </div>
          <div className="cell-sub">{description(r)}</div>
        </div>
      ),
    },
    {
      id: 'scope',
      header: t('roles.colScope'),
      mobile: 'badge',
      render: (r) => (
        <span className="pill">{t(r.scope === 'system' ? 'roles.scopeSystem' : 'roles.scopeTenant')}</span>
      ),
    },
    {
      id: 'permissions',
      header: t('roles.colPermissions'),
      mobile: 'meta',
      render: (r) => (
        <ul className="chips" aria-label={t('roles.colPermissions')}>
          {r.permissions.map((p) => (
            <li key={p} className="chip">
              {p}
            </li>
          ))}
          {(r.deniedPermissions ?? []).map((p) => (
            <li key={'deny-' + p} className="chip" title={t('roles.denied')}>
              {t('roles.deniedPermission', { permission: p })}
            </li>
          ))}
        </ul>
      ),
    },
  ];

  return (
    <div className="page">
      <PageHeader title={t('roles.title')} subtitle={t('roles.subtitle')} />
      <DataTable
        tableId="roles"
        caption={t('roles.title')}
        columns={columns}
        rows={roles.data?.items ?? []}
        rowKey={(r) => r.name}
        loading={roles.loading}
        error={roles.error}
        onRetry={roles.reload}
        onRefresh={roles.reload}
        paging={roles.paging}
        empty={<EmptyState title={t('roles.empty')} />}
      />
    </div>
  );
}
