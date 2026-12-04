import { useCallback, useEffect, useMemo, useState, type FormEvent } from 'react';
import { useTranslation } from 'react-i18next';
import { adminApi } from '../../api';
import { ApiError } from '../../api/ApiError';
import { api } from '../../apiClient';
import { Banner } from '../../components/Banner';
import { CodeBlock } from '../../components/CodeBlock';
import { Collapsible } from '../../components/Collapsible';
import { ConfirmModal } from '../../components/ConfirmModal';
import { ErrorBanner } from '../../components/ErrorBanner';
import { PageHeader } from '../../components/PageHeader';
import { Loading } from '../../components/Spinner';
import { usePageTitle } from '../../context/PageTitleContext';
import { useToast } from '../../context/ToastContext';
import {
  buildPatch,
  groupBySection,
  initialDraft,
  labelKey,
  readPath,
  serverProblems,
  type DraftValue,
  type FieldProblem,
} from '../../lib/settingsForm';
import type { AdminSettings, SettingsFieldInfo } from '../../types';

interface FieldProps {
  field: SettingsFieldInfo;
  value: DraftValue;
  saved: unknown;
  problem?: FieldProblem;
  readOnly: boolean;
  onChange: (value: DraftValue) => void;
}

function SettingField({ field, value, saved, problem, readOnly, onChange }: FieldProps) {
  const { t } = useTranslation();
  const id = 'setting-' + field.path.replace(/\./g, '-');
  const disabled = readOnly || field.environmentOverridden === true;
  const describedBy = id + '-hint' + (problem ? ' ' + id + '-error' : '');
  const common = { id, disabled, 'aria-invalid': problem ? true : undefined, 'aria-describedby': describedBy };
  const text = typeof value === 'string' ? value : '';
  let control;
  if (field.type === 'boolean') {
    control = (
      <label className="checkbox">
        <input {...common} type="checkbox" checked={value === true} onChange={(e) => onChange(e.target.checked)} />
        <span>{t(labelKey(field.path))}</span>
      </label>
    );
  } else if (field.type === 'enum') {
    control = (
      <select {...common} className="input" value={text} onChange={(e) => onChange(e.target.value)}>
        {(field.allowedValues ?? []).map((v) => (
          <option key={v} value={v}>
            {t('serverSettings.values.' + v)}
          </option>
        ))}
      </select>
    );
  } else if (field.type === 'stringList' || field.type === 'syslogServerList') {
    control = (
      <textarea {...common} className="input mono" rows={3} value={text} onChange={(e) => onChange(e.target.value)} />
    );
  } else {
    control = (
      <input
        {...common}
        className={'input' + (field.type === 'integer' || field.secret ? ' mono' : '')}
        type={field.secret ? 'password' : field.type === 'integer' ? 'number' : 'text'}
        min={field.minimum ?? undefined}
        max={field.maximum ?? undefined}
        autoComplete={field.secret ? 'new-password' : 'off'}
        placeholder={
          field.secret ? (saved === '(set)' ? t('serverSettings.secretKeep') : t('admin.secretNotSet')) : undefined
        }
        value={text}
        onChange={(e) => onChange(e.target.value)}
      />
    );
  }
  const hints: string[] = [];
  if (field.type === 'integer' && field.minimum != null && field.maximum != null)
    hints.push(t('serverSettings.range', { min: field.minimum, max: field.maximum }));
  if (field.type === 'stringList') hints.push(t('serverSettings.listHint'));
  if (field.type === 'syslogServerList') hints.push(t('serverSettings.syslogHint'));
  if (field.environmentOverridden && field.environmentVariable)
    hints.push(t('serverSettings.envHint', { name: field.environmentVariable }));
  return (
    <div className="field" data-setting={field.path}>
      <span className="field-label row">
        {field.type === 'boolean' ? null : <label htmlFor={id}>{t(labelKey(field.path))}</label>}
        {field.applyMode === 'live' ? (
          <span className="pill pill-success">{t('serverSettings.live')}</span>
        ) : (
          <span className="pill">{t('serverSettings.restartRequired')}</span>
        )}
        {field.secret && saved === '(set)' ? <span className="pill pill-accent">{t('admin.secretSet')}</span> : null}
        {field.environmentOverridden ? <span className="pill pill-info">{t('admin.envOverride')}</span> : null}
        {field.pendingRestart ? <span className="pill pill-warning">{t('serverSettings.pendingRestart')}</span> : null}
      </span>
      {control}
      {problem ? (
        <span id={id + '-error'} className="field-error" role="alert">
          {t('serverSettings.fieldErrors.' + problem.key, problem.values ?? {})}
        </span>
      ) : null}
      <span id={id + '-hint'} className="field-hint">
        <span className="mono">{field.path}</span>
        {hints.length ? ' · ' + hints.join(' · ') : null}
      </span>
    </div>
  );
}

export function SettingsPage() {
  const { t } = useTranslation();
  const toast = useToast();
  usePageTitle(t('admin.settingsTitle'));
  const [data, setData] = useState<AdminSettings | null>(null);
  const [error, setError] = useState<unknown>(null);
  const [initial, setInitial] = useState<Record<string, DraftValue>>({});
  const [draft, setDraft] = useState<Record<string, DraftValue>>({});
  const [problems, setProblems] = useState<Record<string, FieldProblem>>({});
  const [saveError, setSaveError] = useState<string | null>(null);
  const [saving, setSaving] = useState(false);
  const [confirmRestart, setConfirmRestart] = useState(false);
  const [restarting, setRestarting] = useState(false);
  const [to, setTo] = useState('');
  const [sending, setSending] = useState(false);

  const accept = useCallback((value: AdminSettings) => {
    const values = initialDraft(value.fields ?? [], value.settings);
    setData(value);
    setInitial(values);
    setDraft(values);
    setProblems({});
  }, []);

  const load = useCallback(async () => {
    setError(null);
    try {
      accept(await adminApi.settings(api));
    } catch (e) {
      setError(e);
    }
  }, [accept]);

  useEffect(() => {
    void load();
  }, [load]);

  const fields = useMemo(() => data?.fields ?? [], [data]);
  const pending = useMemo(() => buildPatch(fields, initial, draft), [fields, initial, draft]);
  const writable = data?.writable === true;

  const setValue = (path: string, value: DraftValue) => {
    setDraft((d) => ({ ...d, [path]: value }));
    setProblems((p) => {
      if (!(path in p)) return p;
      const next = { ...p };
      delete next[path];
      return next;
    });
  };

  const save = async (event: FormEvent) => {
    event.preventDefault();
    setSaveError(null);
    if (Object.keys(pending.problems).length) {
      setProblems(pending.problems);
      setSaveError('serverSettings.invalid');
      return;
    }
    setSaving(true);
    try {
      const result = await adminApi.updateSettings(api, pending.patch);
      accept(result);
      toast.success(t((result.pendingRestart ?? []).length ? 'serverSettings.savedRestart' : 'serverSettings.saved'));
    } catch (e) {
      const fromServer = serverProblems(e, fields);
      if (Object.keys(fromServer).length) {
        setProblems(fromServer);
        setSaveError('serverSettings.invalid');
      } else if (e instanceof ApiError && e.code === 'SettingsNotWritable') {
        setSaveError('serverSettings.notWritable');
      } else {
        toast.error(e);
      }
    } finally {
      setSaving(false);
    }
  };

  const restart = async () => {
    await adminApi.restart(api);
    setRestarting(true);
  };

  const sendTest = async (event: FormEvent) => {
    event.preventDefault();
    setSending(true);
    try {
      await adminApi.testEmail(api, to.trim());
      toast.success(t('admin.testEmailSent', { to: to.trim() }));
    } catch (e) {
      toast.error(e);
    } finally {
      setSending(false);
    }
  };

  const shownProblems = { ...problems };
  for (const [path, problem] of Object.entries(pending.problems)) shownProblems[path] ??= problem;
  const pendingRestart = data?.pendingRestart ?? [];
  const dirty = pending.changed.length > 0 || Object.keys(pending.problems).length > 0;

  return (
    <div className="page">
      <PageHeader
        title={t('admin.settingsTitle')}
        subtitle={t('admin.settingsSubtitle')}
        actions={
          data?.restartAvailable ? (
            <button type="button" className="btn" onClick={() => setConfirmRestart(true)} disabled={restarting}>
              {t('serverSettings.restart')}
            </button>
          ) : null
        }
      />
      {error ? <ErrorBanner error={error} onRetry={load} /> : null}
      {!data && !error ? <Loading /> : null}
      {data && !writable ? <Banner tone="warning">{t('serverSettings.notWritable')}</Banner> : null}
      {restarting ? <Banner tone="info">{t('serverSettings.restarting')}</Banner> : null}
      {pendingRestart.length && !restarting ? (
        <Banner tone="warning">
          {t(data?.restartAvailable ? 'serverSettings.pending' : 'serverSettings.pendingManual')}
        </Banner>
      ) : null}
      {data ? (
        <form className="form-stack" onSubmit={save} noValidate>
          {groupBySection(fields).map((group) => (
            <fieldset key={group.section} className="panel form-stack" style={{ margin: 0 }}>
              <legend className="section-title">{t('serverSettings.sections.' + group.section)}</legend>
              <div className="form-grid">
                {group.fields.map((field) => (
                  <SettingField
                    key={field.path}
                    field={field}
                    value={draft[field.path] ?? ''}
                    saved={readPath(data.settings, field.path)}
                    problem={shownProblems[field.path]}
                    readOnly={!writable}
                    onChange={(value) => setValue(field.path, value)}
                  />
                ))}
              </div>
            </fieldset>
          ))}
          {saveError ? <Banner tone="danger">{t(saveError)}</Banner> : null}
          <div className="row">
            <button type="submit" className="btn btn-primary" disabled={!writable || !dirty || saving}>
              {saving ? t('common.saving') : t('common.save')}
            </button>
            <button
              type="button"
              className="btn"
              disabled={!dirty || saving}
              onClick={() => {
                setDraft(initial);
                setProblems({});
                setSaveError(null);
              }}
            >
              {t('serverSettings.discard')}
            </button>
          </div>
        </form>
      ) : null}
      <section className="section panel">
        <h2 className="section-title">{t('admin.testEmail')}</h2>
        <form className="row" style={{ alignItems: 'flex-end' }} onSubmit={sendTest}>
          <div className="field" style={{ flex: 1, minWidth: 220 }}>
            <label htmlFor="test-to">{t('admin.testEmailTo')}</label>
            <input id="test-to" className="input" type="email" value={to} onChange={(e) => setTo(e.target.value)} />
          </div>
          <button type="submit" className="btn btn-primary" disabled={sending || !to.includes('@')}>
            {t('admin.testEmail')}
          </button>
        </form>
      </section>
      {data ? (
        <Collapsible
          title={t('admin.rawSettings')}
          copyValue={JSON.stringify(data.settings, null, 2)}
          defaultOpen={false}
        >
          <CodeBlock text={JSON.stringify(data.settings, null, 2)} />
        </Collapsible>
      ) : null}
      {confirmRestart ? (
        <ConfirmModal
          title={t('serverSettings.restartTitle')}
          body={t('serverSettings.restartBody')}
          confirmLabel={t('serverSettings.restart')}
          danger
          onConfirm={restart}
          onClose={() => setConfirmRestart(false)}
        />
      ) : null}
    </div>
  );
}
