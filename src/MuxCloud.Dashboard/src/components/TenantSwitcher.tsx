import { useState } from 'react';
import { useTranslation } from 'react-i18next';
import { useNavigate } from 'react-router';
import { tenancyApi } from '../api';
import { api } from '../apiClient';
import { useAuth } from '../context/AuthContext';
import { useToast } from '../context/ToastContext';
import { labelKey } from '../lib/labels';
import type { TenantSummary } from '../types';
import { ActionMenu, type MenuItem } from './ActionMenu';
import { Icon } from './Icon';

/**
 * Topbar tenant switcher (D13): shows the session's tenant and the caller's role, lists the caller's other tenants,
 * and switches with POST /v3.0/api/auth/tenant, which issues a new session in the chosen tenant.
 */
export function TenantSwitcher() {
  const { t } = useTranslation();
  const navigate = useNavigate();
  const toast = useToast();
  const { tenant, selectTenant } = useAuth();
  const [tenants, setTenants] = useState<TenantSummary[] | null>(null);
  const [failed, setFailed] = useState(false);

  const load = async () => {
    setFailed(false);
    try {
      setTenants((await tenancyApi.list(api, { pageSize: 100 })).items);
    } catch {
      setFailed(true);
    }
  };

  const name = (x: TenantSummary) => (x.isPersonal ? t('tenant.personal') : x.name);
  const role = (x: TenantSummary) => {
    const key = labelKey('role', x.role);
    return key ? t(key) : x.role;
  };

  const switchTo = async (target: TenantSummary) => {
    try {
      await selectTenant(target.tenantId);
      toast.success(t('tenant.switched', { name: name(target) }));
      navigate('/machines');
    } catch (error) {
      toast.error(error);
    }
  };

  const items: MenuItem[] = [];
  if (tenants === null && !failed) items.push({ label: t('common.loading'), disabled: true, onSelect: () => {} });
  if (failed) items.push({ label: t('tenant.loadFailed'), icon: 'refresh', onSelect: () => void load() });
  for (const x of tenants ?? []) {
    const current = x.tenantId === tenant?.tenantId;
    items.push({
      label: t('tenant.option', { name: name(x), role: role(x) }),
      icon: x.isPersonal ? 'user' : 'users',
      checked: current,
      onSelect: () => (current ? undefined : void switchTo(x)),
    });
  }
  items.push({
    label: t('tenant.createTeam'),
    icon: 'plus',
    separatorBefore: true,
    onSelect: () => navigate('/team/settings?create=1'),
  });
  items.push({ label: t('tenant.invitations'), icon: 'mail', onSelect: () => navigate('/invitations') });

  if (!tenant) return null;
  return (
    <span className="tenant-switcher" data-testid="tenant-switcher">
      <ActionMenu
        items={items}
        label={t('tenant.switch')}
        onOpen={() => {
          if (!tenants) void load();
        }}
        trigger={
          <>
            <Icon name={tenant.isPersonal ? 'user' : 'users'} size={15} />
            <span className="tenant-name truncate">{name(tenant)}</span>
            <span className="pill tenant-role" title={t('teamSettings.yourRole')}>
              {role(tenant)}
            </span>
          </>
        }
      />
    </span>
  );
}
