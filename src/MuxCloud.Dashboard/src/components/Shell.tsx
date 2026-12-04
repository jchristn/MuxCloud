import { useEffect, useState, type ReactNode } from 'react';
import { useTranslation } from 'react-i18next';
import { NavLink, useLocation, useNavigate } from 'react-router';
import { useAuth } from '../context/AuthContext';
import { useEvents } from '../context/EventsContext';
import { useCurrentTitle } from '../context/PageTitleContext';
import { usePersistentState } from '../hooks/usePersistentState';
import { APP_VERSION } from '../appVersion';
import { Icon } from './Icon';
import { LanguageSelector } from './LanguageSelector';
import { Logo } from './Logo';
import { ThemeToggle } from './ThemeToggle';
import { TopbarSlotProvider, useTopbarSlotHost } from '../context/TopbarSlotContext';
import { Permissions, canAny } from '../lib/permissions';
import { EnvironmentChip } from './EnvironmentChip';
import { TenantSwitcher } from './TenantSwitcher';

const GITHUB_URL = 'https://github.com/jchristn/MuxCloud';

interface NavItem {
  to: string;
  key: string;
  icon: string;
  end?: boolean;
  /** Shown when the session holds any of these permissions (GET /v3.0/api/auth/permissions); always when absent. */
  any?: string[];
}

interface NavGroup {
  key: string;
  items: NavItem[];
}

const SYSTEM = [Permissions.SystemAdmin];

const GROUPS: NavGroup[] = [
  {
    key: 'nav.groupWork',
    items: [
      { to: '/machines', key: 'nav.machines', icon: 'server', any: [Permissions.MachinesRead] },
      { to: '/conversations', key: 'nav.conversations', icon: 'messages', any: [Permissions.MachinesRead] },
    ],
  },
  {
    key: 'nav.groupTeam',
    items: [
      { to: '/team/members', key: 'nav.members', icon: 'users', any: [Permissions.MembersRead] },
      { to: '/team/roles', key: 'nav.roles', icon: 'list' },
      { to: '/team/settings', key: 'nav.teamSettings', icon: 'settings', any: [Permissions.TenantRead] },
      { to: '/invitations', key: 'nav.invitations', icon: 'inbox' },
    ],
  },
  {
    key: 'nav.groupAccount',
    items: [
      { to: '/account', key: 'nav.account', icon: 'user', end: true },
      { to: '/account/security', key: 'nav.security', icon: 'lock' },
      { to: '/account/credentials', key: 'nav.credentials', icon: 'key', any: [Permissions.CredentialsOwn] },
      { to: '/account/billing', key: 'nav.billing', icon: 'card', any: [Permissions.BillingRead] },
    ],
  },
  {
    key: 'nav.groupObserve',
    items: [
      { to: '/audit', key: 'nav.adminAudit', icon: 'shield', any: [Permissions.AuditRead, Permissions.SystemAdmin] },
      {
        to: '/requests',
        key: 'nav.adminRequests',
        icon: 'activity',
        any: [Permissions.RequestsRead, Permissions.SystemAdmin],
      },
    ],
  },
  {
    key: 'nav.groupAdmin',
    items: [
      { to: '/admin', key: 'nav.adminOverview', icon: 'gauge', end: true, any: SYSTEM },
      { to: '/admin/users', key: 'nav.adminUsers', icon: 'users', any: SYSTEM },
      { to: '/admin/machines', key: 'nav.adminMachines', icon: 'layers', any: SYSTEM },
      { to: '/admin/plans', key: 'nav.adminPlans', icon: 'tag', any: SYSTEM },
      { to: '/admin/overrides', key: 'nav.adminOverrides', icon: 'key', any: SYSTEM },
      { to: '/admin/credentials', key: 'nav.adminCredentials', icon: 'key', any: SYSTEM },
      { to: '/admin/explorer', key: 'nav.adminExplorer', icon: 'terminal', any: SYSTEM },
      { to: '/admin/settings', key: 'nav.adminSettings', icon: 'settings', any: SYSTEM },
    ],
  },
];

function LiveStatus() {
  const { t } = useTranslation();
  const { state } = useEvents();
  const map = {
    open: { cls: 'pill-success', key: 'shell.live', tip: 'shell.liveTooltip' },
    connecting: { cls: 'pill-warning', key: 'shell.connecting', tip: 'shell.offlineTooltip' },
    closed: { cls: 'pill-danger', key: 'shell.offline', tip: 'shell.offlineTooltip' },
  }[state];
  return (
    <span className={'pill ' + map.cls} title={t(map.tip)} data-testid="live-status">
      <span className="dot" aria-hidden="true" />
      {t(map.key)}
    </span>
  );
}

/** Authenticated layout: grouped sidebar, topbar with context and utilities, scrollable workspace. */
export function Shell({ children, flush = false }: { children: ReactNode; flush?: boolean }) {
  return (
    <TopbarSlotProvider>
      <ShellFrame flush={flush}>{children}</ShellFrame>
    </TopbarSlotProvider>
  );
}

function ShellFrame({ children, flush }: { children: ReactNode; flush: boolean }) {
  const { t } = useTranslation();
  const { setSlot, custom } = useTopbarSlotHost();
  const { user, logout, permissions } = useAuth();
  const title = useCurrentTitle();
  const navigate = useNavigate();
  const location = useLocation();
  const [collapsed, setCollapsed] = usePersistentState('muxcloud.sidebar.collapsed', false);
  const [drawer, setDrawer] = useState(false);

  useEffect(() => setDrawer(false), [location.pathname]);

  // A system administrator's flag also unlocks the admin group if the permissions route has not answered yet.
  const granted = user?.isAdmin ? [...permissions, Permissions.SystemAdmin] : permissions;
  const groups = GROUPS.map((g) => ({
    ...g,
    items: g.items.filter((i) => !i.any || canAny(granted, ...i.any)),
  })).filter((g) => g.items.length > 0);

  return (
    <div className={'shell' + (collapsed ? ' collapsed' : '') + (drawer ? ' drawer-open' : '')}>
      <a className="skip-link" href="#main">
        {t('shell.skipToContent')}
      </a>
      <aside className="sidebar">
        <div className="sidebar-head">
          <NavLink to="/machines" className="sidebar-brand" aria-label={t('common.appName')}>
            <Logo className="brand-logo" onDark />
            <span className="brand-name">
              <span className="brand-cloud">{t('common.appName')}</span>
            </span>
          </NavLink>
          <button
            type="button"
            className="icon-btn drawer-close mobile-only"
            onClick={() => setDrawer(false)}
            aria-label={t('nav.closeMenu')}
            title={t('nav.closeMenu')}
          >
            <Icon name="x" />
          </button>
        </div>
        <nav className="sidebar-nav" aria-label={t('nav.mainNavigation')}>
          {groups.map((group) => (
            <div className="nav-group" key={group.key}>
              <div className="nav-group-label">{t(group.key)}</div>
              {group.items.map((item) => (
                <NavLink
                  key={item.to}
                  to={item.to}
                  end={item.end}
                  className={({ isActive }) => 'nav-link' + (isActive ? ' active' : '')}
                  title={collapsed ? t(item.key) : undefined}
                >
                  <Icon name={item.icon} />
                  <span className="label">{t(item.key)}</span>
                </NavLink>
              ))}
            </div>
          ))}
        </nav>
        <div className="sidebar-footer">
          <a
            href="/machines?add=1"
            onClick={(e) => {
              e.preventDefault();
              navigate('/machines?add=1');
            }}
          >
            <Icon name="plug" size={14} />
            <span className="label">{t('shell.tour')}</span>
          </a>
          <a
            href="/legal/terms"
            onClick={(e) => {
              e.preventDefault();
              navigate('/legal/terms');
            }}
          >
            <Icon name="book" size={14} />
            <span className="label">{t('shell.legal')}</span>
          </a>
          <span className="mobile-only">
            <LanguageSelector variant="sidebar" />
          </span>
          <span className="label">{t('shell.version', { version: '\u2066' + APP_VERSION + '\u2069' })}</span>
        </div>
      </aside>
      {drawer ? <div className="drawer-backdrop" onClick={() => setDrawer(false)} /> : null}
      <div className="main">
        <header className={'topbar' + (custom ? ' topbar-compact' : '')}>
          <button
            type="button"
            className="icon-btn mobile-only"
            onClick={() => setDrawer(!drawer)}
            aria-label={drawer ? t('nav.closeMenu') : t('nav.openMenu')}
            title={t('nav.openMenu')}
          >
            <Icon name="menu" />
          </button>
          <button
            type="button"
            className="icon-btn desktop-only"
            onClick={() => setCollapsed(!collapsed)}
            aria-label={collapsed ? t('nav.expand') : t('nav.collapse')}
            title={collapsed ? t('nav.expand') : t('nav.collapse')}
          >
            <Icon name={collapsed ? 'chevronsRight' : 'chevronsLeft'} className="flip-rtl" />
          </button>
          {collapsed ? (
            <NavLink
              to="/machines"
              className="topbar-brand desktop-only"
              aria-label={t('common.appName')}
              title={t('common.appName')}
            >
              <Logo className="topbar-logo" wordmark />
            </NavLink>
          ) : null}
          {custom ? null : (
            <div className="topbar-title" title={title}>
              {title}
            </div>
          )}
          {custom ? null : <LiveStatus />}
          <div className="topbar-slot" ref={setSlot} />
          {custom ? null : <span className="topbar-spacer" />}
          <TenantSwitcher />
          {custom ? null : <EnvironmentChip />}
          <span className="principal" title={user ? t('shell.signedInAs', { email: user.email }) : undefined}>
            <Icon name="user" size={16} />
            <span className="email">{user?.email}</span>
            {user?.isAdmin ? (
              <span className="pill pill-accent" title={t('shell.adminTooltip')}>
                {t('shell.admin')}
              </span>
            ) : null}
          </span>
          <div className="topbar-actions">
            <span className="desktop-only">
              <LanguageSelector />
            </span>
            <ThemeToggle />
            <a
              className="icon-btn desktop-only topbar-github"
              href={GITHUB_URL}
              target="_blank"
              rel="noreferrer"
              aria-label={t('shell.github')}
              title={t('shell.github')}
            >
              <Icon name="github" />
            </a>
            <button
              type="button"
              className="icon-btn"
              onClick={async () => {
                await logout();
                navigate('/login');
              }}
              aria-label={t('shell.logout')}
              title={t('shell.logout')}
            >
              <Icon name="logout" className="flip-rtl" />
            </button>
          </div>
        </header>
        <main id="main" className={'content' + (flush ? ' flush' : '')}>
          {children}
        </main>
      </div>
    </div>
  );
}
