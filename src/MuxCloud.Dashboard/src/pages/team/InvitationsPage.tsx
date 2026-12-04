import { useState } from 'react';
import { useTranslation } from 'react-i18next';
import { useNavigate } from 'react-router';
import { tenancyApi } from '../../api';
import { api } from '../../apiClient';
import { DataTable, EmptyState, type Column } from '../../components/DataTable';
import { EnumPill } from '../../components/Label';
import { PageHeader } from '../../components/PageHeader';
import { useAuth } from '../../context/AuthContext';
import { usePageTitle } from '../../context/PageTitleContext';
import { useToast } from '../../context/ToastContext';
import { useServerTable } from '../../hooks/useServerTable';
import { useLocale } from '../../i18n/runtime';
import { formatDateTime, formatRelativeTime } from '../../lib/format';
import type { Invitation } from '../../types';

/**
 * Invitations to the caller's email in any tenant (GET /v3.0/api/invitations). Accepting joins the tenant and offers
 * to switch to it; the email's link lands here.
 */
export function InvitationsPage() {
  const { t } = useTranslation();
  const locale = useLocale();
  const toast = useToast();
  const navigate = useNavigate();
  const { selectTenant } = useAuth();
  usePageTitle(t('invitations.title'));
  const [busy, setBusy] = useState<string | null>(null);
  const inbox = useServerTable<Invitation>('inbox', [], (query) => tenancyApi.inbox(api, query));

  const act = async (invitation: Invitation, accept: boolean) => {
    setBusy(invitation.id);
    try {
      if (accept) {
        const joined = await tenancyApi.accept(api, invitation.id);
        toast.success(t('invitations.accepted', { name: joined.name }));
        await selectTenant(joined.tenantId);
        navigate('/machines');
        return;
      }
      await tenancyApi.decline(api, invitation.id);
      toast.success(t('invitations.declined'));
      await inbox.reload();
    } catch (error) {
      toast.error(error);
    } finally {
      setBusy(null);
    }
  };

  const columns: Column<Invitation>[] = [
    {
      id: 'tenant',
      header: t('invitations.colTeam'),
      pinned: true,
      mobile: 'title',
      render: (i) => <span className="cell-title">{i.tenantName ?? i.tenantId}</span>,
    },
    { id: 'role', header: t('team.role'), mobile: 'badge', render: (i) => <EnumPill group="role" value={i.role} /> },
    {
      id: 'expires',
      header: t('team.expires'),
      sortKey: 'expiresUtc',
      mobile: 'meta',
      className: 'nowrap',
      render: (i) => (
        <span title={formatDateTime(locale, i.expiresUtc)}>{formatRelativeTime(locale, i.expiresUtc)}</span>
      ),
    },
    {
      id: 'respond',
      header: t('common.actions'),
      pinned: true,
      mobile: 'meta',
      className: 'nowrap',
      render: (i) => (
        <span className="row">
          <button
            type="button"
            className="btn btn-sm btn-primary"
            disabled={busy !== null}
            onClick={() => void act(i, true)}
          >
            {t('invitations.accept')}
          </button>
          <button type="button" className="btn btn-sm" disabled={busy !== null} onClick={() => void act(i, false)}>
            {t('invitations.decline')}
          </button>
        </span>
      ),
    },
  ];

  return (
    <div className="page">
      <PageHeader title={t('invitations.title')} subtitle={t('invitations.subtitle')} />
      <DataTable
        tableId="inbox"
        caption={t('invitations.title')}
        columns={columns}
        rows={inbox.data?.items ?? []}
        rowKey={(i) => i.id}
        loading={inbox.loading}
        error={inbox.error}
        onRetry={inbox.reload}
        onRefresh={inbox.reload}
        paging={inbox.paging}
        empty={<EmptyState icon="inbox" title={t('invitations.empty')} body={t('invitations.emptyBody')} />}
      />
    </div>
  );
}
