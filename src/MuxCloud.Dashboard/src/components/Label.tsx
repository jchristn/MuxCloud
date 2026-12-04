import { useTranslation } from 'react-i18next';
import { labelKey } from '../lib/labels';

/** A wire enum shown with its catalog label (`labels.<group>.<value>`), or as-is in monospace when unknown. */
export function EnumLabel({ group, value }: { group: string; value: string | null | undefined }) {
  const { t } = useTranslation();
  if (!value) return null;
  const key = labelKey(group, value);
  return key ? <>{t(key)}</> : <span className="mono">{value}</span>;
}

/** Pill tone for a role, invitation status, or audit result. */
function tone(group: string, value: string): string {
  const v = value.toLowerCase();
  if (group === 'role') return v === 'owner' ? 'pill-accent' : v === 'admin' ? 'pill-info' : '';
  if (group === 'invitationStatus') return v === 'pending' ? 'pill-warning' : v === 'accepted' ? 'pill-success' : '';
  if (group === 'auditResult')
    return v === 'success' ? 'pill-success' : v === 'denied' || v === 'failure' ? 'pill-danger' : '';
  return '';
}

/** A wire enum as a pill with its catalog label. */
export function EnumPill({ group, value }: { group: string; value: string | null | undefined }) {
  if (!value) return null;
  return (
    <span className={'pill ' + tone(group, value)}>
      <EnumLabel group={group} value={value} />
    </span>
  );
}
