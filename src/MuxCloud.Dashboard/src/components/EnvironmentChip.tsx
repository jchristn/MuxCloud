import { useEffect, useState } from 'react';
import { useTranslation } from 'react-i18next';
import { healthApi } from '../api';
import { api } from '../apiClient';

/**
 * Header environment chip (DASHBOARD_STYLE_AND_USABILITY.md "Header Requirements"): the server this dashboard talks
 * to, with the server's version in the tooltip, so an operator can tell production from a local server at a glance.
 */
export function EnvironmentChip() {
  const { t } = useTranslation();
  const [version, setVersion] = useState<string | null>(null);
  const host = window.location.host;
  const local = /^(127\.0\.0\.1|\[::1\])(:\d+)?$/.test(host);

  useEffect(() => {
    let live = true;
    healthApi
      .get(api)
      .then((health) => live && setVersion(health.version))
      .catch(() => live && setVersion(null));
    return () => {
      live = false;
    };
  }, []);

  return (
    <span
      className={'pill env-chip desktop-only' + (local ? ' pill-warning' : '')}
      title={version ? t('shell.environmentVersion', { host, version }) : t('shell.environment', { host })}
      data-testid="environment-chip"
    >
      <span className="mono truncate">{host}</span>
    </span>
  );
}
