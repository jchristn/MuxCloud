import type { ReactNode } from 'react';
import { useTranslation } from 'react-i18next';
import { CopyableId } from '../../components/CopyButton';
import { EnumLabel, EnumPill } from '../../components/Label';
import { Modal } from '../../components/Modal';
import { useLocale } from '../../i18n/runtime';
import { formatDateTime } from '../../lib/format';
import type { AuditRecord } from '../../types';

/** One audit record, field by field (View). Empty fields are left out. */
export function AuditDetailModal({
  record,
  onClose,
  onJson,
}: {
  record: AuditRecord;
  onClose: () => void;
  onJson: () => void;
}) {
  const { t } = useTranslation();
  const locale = useLocale();
  const rows: [string, ReactNode][] = [
    [t('audit.colWhen'), formatDateTime(locale, record.createdUtc)],
    [t('audit.colEvent'), <EnumLabel key="e" group="auditEvent" value={record.eventType} />],
    [t('audit.eventCode'), <span className="mono">{record.eventType}</span>],
    [t('audit.colResult'), record.result ? <EnumPill group="auditResult" value={record.result} /> : null],
    [t('audit.reason'), record.reason],
    [t('audit.message'), record.message],
    [t('audit.colPrincipal'), record.principal],
    [
      t('audit.principalType'),
      record.principalType ? <EnumLabel group="principalType" value={record.principalType} /> : null,
    ],
    [t('requests.userId'), record.userId ? <CopyableId value={record.userId} /> : null],
    [t('adminCredentials.tenant'), record.tenantId ? <CopyableId value={record.tenantId} /> : null],
    [t('audit.colSource'), record.sourceIp ? <span className="mono">{record.sourceIp}</span> : null],
    [
      t('audit.resource'),
      record.resourceId ? <span className="mono">{record.resourceType + ' ' + record.resourceId}</span> : null,
    ],
    [t('audit.request'), record.path ? <span className="mono">{record.method + ' ' + record.path}</span> : null],
    [t('audit.statusCode'), record.statusCode ? <span className="mono">{record.statusCode}</span> : null],
    [t('audit.operation'), record.requestType ? <span className="mono">{record.requestType}</span> : null],
    [t('audit.authz'), record.authzResult ? <EnumLabel group="authzResult" value={record.authzResult} /> : null],
    [
      t('audit.permission'),
      record.requiredPermission ? <span className="mono">{record.requiredPermission}</span> : null,
    ],
    [t('audit.requestId'), record.requestId ? <CopyableId value={record.requestId} /> : null],
    [t('audit.traceId'), record.traceId ? <CopyableId value={record.traceId} /> : null],
    [t('common.id'), <CopyableId key="id" value={record.id} />],
  ];
  return (
    <Modal
      title={t('audit.detailTitle')}
      size="lg"
      onClose={onClose}
      footer={
        <>
          <button type="button" className="btn" onClick={onJson}>
            {t('common.viewJson')}
          </button>
          <button type="button" className="btn btn-primary" onClick={onClose} data-autofocus>
            {t('common.close')}
          </button>
        </>
      }
    >
      <dl className="kv" data-testid="audit-detail">
        {rows
          .filter(([, value]) => value !== null && value !== undefined && value !== '')
          .map(([label, value]) => (
            <div key={label} style={{ display: 'contents' }}>
              <dt>{label}</dt>
              <dd>{value}</dd>
            </div>
          ))}
      </dl>
    </Modal>
  );
}
