import { useState } from 'react';
import { useTranslation } from 'react-i18next';
import { tenancyApi } from '../../api';
import { api } from '../../apiClient';
import { Banner } from '../../components/Banner';
import { ConfirmModal } from '../../components/ConfirmModal';
import { DataTable, EmptyState, type Column } from '../../components/DataTable';
import { Icon } from '../../components/Icon';
import { EnumPill } from '../../components/Label';
import { PageHeader } from '../../components/PageHeader';
import { useAuth } from '../../context/AuthContext';
import { usePageTitle } from '../../context/PageTitleContext';
import { useToast } from '../../context/ToastContext';
import { useServerTable } from '../../hooks/useServerTable';
import { useLocale } from '../../i18n/runtime';
import { formatDate, formatDateTime, formatRelativeTime } from '../../lib/format';
import { Permissions } from '../../lib/permissions';
import type { Invitation, Member } from '../../types';
import { InviteModal, MemberPermissionsModal, RoleModal } from './TeamModals';

type Dialog =
  | { kind: 'invite' }
  | { kind: 'role'; member: Member }
  | { kind: 'permissions'; member: Member }
  | { kind: 'remove'; member: Member }
  | { kind: 'revoke'; invitation: Invitation };

/** The session tenant's members and, for those who manage invitations, its invitations (REST_API.md "Members"). */
export function MembersPage() {
  const { t } = useTranslation();
  const locale = useLocale();
  const toast = useToast();
  const { tenant, user, can } = useAuth();
  usePageTitle(t('team.membersTitle'));
  const tenantId = tenant?.tenantId ?? '';
  const manages = can(Permissions.MembersManage);
  const transfers = can(Permissions.TenantTransfer);
  const invites = can(Permissions.InvitationsManage) && !tenant?.isPersonal;
  const [dialog, setDialog] = useState<Dialog | null>(null);

  const members = useServerTable<Member>('members', [], (query) => tenancyApi.members(api, tenantId, query));
  const invitations = useServerTable<Invitation>(
    'invitations',
    [],
    (query) => (invites ? tenancyApi.invitations(api, tenantId, query) : Promise.resolve(emptyPage<Invitation>())),
    { prefix: 'inv.' },
  );

  const fullName = (m: Member) =>
    [m.firstName, m.lastName].filter(Boolean).length
      ? t('team.fullName', { first: m.firstName ?? '', last: m.lastName ?? '' }).trim()
      : '';
  const canEdit = (m: Member) =>
    manages && m.userId !== user?.id && (m.role !== 'owner' || transfers) && !tenant?.isPersonal;

  const memberColumns: Column<Member>[] = [
    {
      id: 'email',
      header: t('common.email'),
      sortKey: 'email',
      pinned: true,
      mobile: 'title',
      render: (m) => (
        <div className="cell-stack">
          <div className="cell-title truncate">
            {fullName(m) || m.email}
            {m.userId === user?.id ? <span className="pill">{t('team.you')}</span> : null}
          </div>
          {fullName(m) ? <div className="cell-sub truncate">{m.email}</div> : null}
        </div>
      ),
    },
    {
      id: 'role',
      header: t('team.role'),
      sortKey: 'role',
      mobile: 'badge',
      render: (m) => <EnumPill group="role" value={m.role} />,
    },
    {
      id: 'joined',
      header: t('team.joined'),
      sortKey: 'createdUtc',
      mobile: 'meta',
      className: 'nowrap',
      render: (m) => <span title={formatDateTime(locale, m.joinedUtc)}>{formatDate(locale, m.joinedUtc)}</span>,
    },
    { id: 'id', header: t('common.id'), defaultHidden: true, className: 'mono nowrap', render: (m) => m.userId },
  ];

  const invitationColumns: Column<Invitation>[] = [
    { id: 'email', header: t('common.email'), sortKey: 'email', pinned: true, mobile: 'title', render: (i) => i.email },
    { id: 'role', header: t('team.role'), mobile: 'badge', render: (i) => <EnumPill group="role" value={i.role} /> },
    {
      id: 'status',
      header: t('common.status'),
      sortKey: 'status',
      mobile: 'badge',
      render: (i) => <EnumPill group="invitationStatus" value={i.status} />,
    },
    {
      id: 'invitedBy',
      header: t('team.invitedBy'),
      mobile: 'meta',
      render: (i) => i.invitedByEmail ?? <span className="mono">{i.invitedByUserId}</span>,
    },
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
      id: 'created',
      header: t('common.created'),
      sortKey: 'createdUtc',
      defaultHidden: true,
      className: 'nowrap',
      render: (i) => formatDateTime(locale, i.createdUtc),
    },
  ];

  return (
    <div className="page">
      <PageHeader
        title={t('team.membersTitle')}
        subtitle={t('team.membersSubtitle', { tenant: tenant?.isPersonal ? t('tenant.personal') : tenant?.name })}
        actions={
          invites ? (
            <button type="button" className="btn btn-primary" onClick={() => setDialog({ kind: 'invite' })}>
              <Icon name="mail" size={16} />
              {t('team.invite')}
            </button>
          ) : undefined
        }
      />
      {tenant?.isPersonal ? <Banner tone="info">{t('team.personalNotice')}</Banner> : null}
      <section className="section">
        <DataTable
          tableId="members"
          caption={t('team.membersTitle')}
          columns={memberColumns}
          rows={members.data?.items ?? []}
          rowKey={(m) => m.userId}
          loading={members.loading}
          error={members.error}
          onRetry={members.reload}
          onRefresh={members.reload}
          paging={members.paging}
          onRowClick={(m) => setDialog({ kind: 'permissions', member: m })}
          rowActions={(m) => [
            {
              label: t('team.viewPermissions'),
              icon: 'eye',
              onSelect: () => setDialog({ kind: 'permissions', member: m }),
            },
            {
              label: t('team.changeRole'),
              icon: 'edit',
              onSelect: () => setDialog({ kind: 'role', member: m }),
              disabled: !canEdit(m),
            },
            {
              label: t('team.removeMember'),
              icon: 'trash',
              danger: true,
              separatorBefore: true,
              onSelect: () => setDialog({ kind: 'remove', member: m }),
              disabled: !canEdit(m),
            },
          ]}
          empty={<EmptyState icon="users" title={t('team.noMembers')} />}
        />
      </section>
      {invites ? (
        <section className="section">
          <h2 className="section-title">{t('team.invitationsTitle')}</h2>
          <DataTable
            tableId="tenant-invitations"
            caption={t('team.invitationsTitle')}
            columns={invitationColumns}
            rows={invitations.data?.items ?? []}
            rowKey={(i) => i.id}
            loading={invitations.loading}
            error={invitations.error}
            onRetry={invitations.reload}
            onRefresh={invitations.reload}
            paging={invitations.paging}
            rowActions={(i) => [
              {
                label: t('team.revokeInvitation'),
                icon: 'x',
                danger: true,
                onSelect: () => setDialog({ kind: 'revoke', invitation: i }),
                disabled: i.status !== 'pending',
              },
            ]}
            empty={<EmptyState icon="mail" title={t('team.noInvitations')} body={t('team.noInvitationsBody')} />}
          />
        </section>
      ) : null}

      {dialog?.kind === 'invite' ? (
        <InviteModal
          tenantId={tenantId}
          onClose={() => setDialog(null)}
          onInvited={(i) => {
            toast.success(t('team.invited', { email: i.email }));
            void invitations.reload();
          }}
        />
      ) : null}
      {dialog?.kind === 'role' ? (
        <RoleModal
          tenantId={tenantId}
          member={dialog.member}
          canTransfer={transfers}
          onClose={() => setDialog(null)}
          onSaved={() => {
            toast.success(t('team.roleChanged'));
            void members.reload();
          }}
        />
      ) : null}
      {dialog?.kind === 'permissions' ? (
        <MemberPermissionsModal tenantId={tenantId} member={dialog.member} onClose={() => setDialog(null)} />
      ) : null}
      {dialog?.kind === 'remove' ? (
        <ConfirmModal
          title={t('team.removeTitle', { email: dialog.member.email })}
          body={t('team.removeBody')}
          confirmLabel={t('team.removeMember')}
          danger
          onClose={() => setDialog(null)}
          onConfirm={async () => {
            await tenancyApi.removeMember(api, tenantId, dialog.member.userId);
            toast.success(t('team.removed'));
            await members.reload();
          }}
        />
      ) : null}
      {dialog?.kind === 'revoke' ? (
        <ConfirmModal
          title={t('team.revokeTitle', { email: dialog.invitation.email })}
          body={t('team.revokeBody')}
          confirmLabel={t('team.revokeInvitation')}
          danger
          onClose={() => setDialog(null)}
          onConfirm={async () => {
            await tenancyApi.revokeInvitation(api, tenantId, dialog.invitation.id);
            await invitations.reload();
          }}
        />
      ) : null}
    </div>
  );
}

function emptyPage<T>() {
  return { items: [] as T[], pageNumber: 1, pageSize: 25, totalCount: 0, totalPages: 0 };
}
