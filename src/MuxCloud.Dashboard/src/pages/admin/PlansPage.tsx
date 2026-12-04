import { useCallback, useEffect, useState, type FormEvent } from 'react';
import { useTranslation } from 'react-i18next';
import { adminApi } from '../../api';
import { api } from '../../apiClient';
import { YesNo } from '../../components/Badges';
import { CopyableId } from '../../components/CopyButton';
import { DataTable, EmptyState, type Column } from '../../components/DataTable';
import { ErrorBanner } from '../../components/ErrorBanner';
import { FormField, useServerFieldErrors } from '../../components/FormField';
import { Icon } from '../../components/Icon';
import { JsonViewerModal } from '../../components/JsonViewerModal';
import { Modal } from '../../components/Modal';
import { PageHeader } from '../../components/PageHeader';
import { usePageTitle } from '../../context/PageTitleContext';
import { useToast } from '../../context/ToastContext';
import { useLocale } from '../../i18n/runtime';
import { FEATURE_KEYS } from '../../lib/entitlements';
import { formatCurrency } from '../../lib/format';
import type { Plan, PlanRequest } from '../../types';

/** A plan code is a wire identifier, the same in every language. */
const PLAN_CODE_EXAMPLE = 'pro';

interface FeatureRow {
  key: string;
  limit: string;
}

function PlanModal({
  plan,
  mode,
  onClose,
  onSaved,
}: {
  plan: Plan | null;
  mode: 'create' | 'edit' | 'duplicate' | 'view';
  onClose: () => void;
  onSaved: (plan: Plan) => void;
}) {
  const { t } = useTranslation();
  const [form, setForm] = useState({
    code: mode === 'duplicate' ? (plan?.code ?? '') + '-copy' : (plan?.code ?? ''),
    name: plan?.name ?? '',
    priceCents: String(plan?.priceCents ?? 0),
    currency: plan?.currency ?? 'usd',
    interval: plan?.interval ?? 'month',
    active: plan?.active ?? true,
    public: plan?.public ?? true,
  });
  const [features, setFeatures] = useState<FeatureRow[]>(
    plan
      ? plan.features.map((f) => ({ key: f.key, limit: f.limit === null ? '' : String(f.limit) }))
      : FEATURE_KEYS.map((key) => ({ key, limit: '' })),
  );
  const [busy, setBusy] = useState(false);
  const [error, setError] = useState<unknown>(null);
  const [touched, setTouched] = useState(false);
  const server = useServerFieldErrors(error);
  const readOnly = mode === 'view';
  const price = Number(form.priceCents);
  const codeOk = /^[a-z0-9][a-z0-9-]{0,63}$/.test(form.code);
  const priceOk = form.priceCents.trim() !== '' && Number.isInteger(price) && price >= 0;
  const currencyOk = /^[a-zA-Z]{3}$/.test(form.currency.trim());
  const message = (field: string, ok: boolean, key: string) => (touched && !ok ? t(key) : server(field));
  const codeMessage = message('code', codeOk, form.code ? 'errors.detail.Invalid' : 'errors.detail.Required');
  const nameMessage = message('name', form.name.trim().length > 0, 'errors.detail.Required');
  const priceMessage = message('priceCents', priceOk, 'errors.detail.Negative');
  const currencyMessage = message('currency', currencyOk, 'errors.detail.Invalid');
  const valid =
    codeOk &&
    form.name.trim().length > 0 &&
    priceOk &&
    currencyOk &&
    features.every((f) => f.key.trim() && (f.limit === '' || /^\d+$/.test(f.limit)));
  const fieldMessages = [codeMessage, nameMessage, priceMessage, currencyMessage, server('features')];

  const submit = async (event: FormEvent) => {
    event.preventDefault();
    setTouched(true);
    if (!valid || readOnly) return;
    setBusy(true);
    setError(null);
    const body: PlanRequest = {
      code: form.code,
      name: form.name.trim(),
      priceCents: price,
      currency: form.currency.trim().toLowerCase(),
      interval: form.interval,
      active: form.active,
      public: form.public,
      features: features.map((f) => ({ key: f.key.trim(), limit: f.limit === '' ? null : Number(f.limit) })),
    };
    try {
      onSaved(
        mode === 'edit' && plan ? await adminApi.updatePlan(api, plan.id, body) : await adminApi.createPlan(api, body),
      );
      onClose();
    } catch (e) {
      setError(e);
      setBusy(false);
    }
  };

  return (
    <Modal
      title={mode === 'edit' ? t('admin.editPlan') : mode === 'view' ? t('admin.viewPlan') : t('admin.newPlan')}
      subtitle={(mode === 'edit' || mode === 'view') && plan ? <CopyableId value={plan.id} /> : undefined}
      size="lg"
      onClose={onClose}
      blocking={busy}
      footer={
        <>
          <button type="button" className="btn" onClick={onClose} disabled={busy}>
            {t('common.cancel')}
          </button>
          {readOnly ? null : (
            <button type="submit" form="plan-form" className="btn btn-primary" disabled={busy}>
              {busy ? t('common.saving') : t('common.save')}
            </button>
          )}
        </>
      }
    >
      <form id="plan-form" className="form-stack" onSubmit={submit} noValidate>
        {error && !fieldMessages.some(Boolean) ? <ErrorBanner error={error} /> : null}
        {server('features') ? <ErrorBanner error={error} /> : null}
        <fieldset className="plain-fieldset" disabled={readOnly}>
          <div className="form-grid">
            <FormField id="p-code" label={t('admin.planCode')} error={codeMessage}>
              <input
                id="p-code"
                className="input mono"
                value={form.code}
                disabled={mode === 'edit'}
                onChange={(e) => setForm({ ...form, code: e.target.value.toLowerCase() })}
                onBlur={() => setTouched(true)}
                placeholder={PLAN_CODE_EXAMPLE}
                aria-invalid={!!codeMessage}
                aria-describedby="p-code-msg"
              />
            </FormField>
            <FormField id="p-name" label={t('admin.planName')} error={nameMessage}>
              <input
                id="p-name"
                className="input"
                value={form.name}
                onChange={(e) => setForm({ ...form, name: e.target.value })}
                aria-invalid={!!nameMessage}
                aria-describedby="p-name-msg"
              />
            </FormField>
            <FormField id="p-price" label={t('admin.planPrice')} error={priceMessage}>
              <input
                id="p-price"
                className="input"
                inputMode="numeric"
                value={form.priceCents}
                onChange={(e) => setForm({ ...form, priceCents: e.target.value })}
                aria-invalid={!!priceMessage}
                aria-describedby="p-price-msg"
              />
            </FormField>
            <FormField id="p-currency" label={t('admin.planCurrency')} error={currencyMessage}>
              <input
                id="p-currency"
                className="input"
                value={form.currency}
                maxLength={3}
                onChange={(e) => setForm({ ...form, currency: e.target.value })}
                aria-invalid={!!currencyMessage}
                aria-describedby="p-currency-msg"
              />
            </FormField>
            <div className="field">
              <label htmlFor="p-interval">{t('admin.planInterval')}</label>
              <select
                id="p-interval"
                className="select"
                value={form.interval}
                onChange={(e) => setForm({ ...form, interval: e.target.value })}
              >
                <option value="month">{t('billing.intervalMonth')}</option>
                <option value="year">{t('billing.intervalYear')}</option>
              </select>
            </div>
          </div>
          <label className="checkbox">
            <input
              type="checkbox"
              checked={form.active}
              onChange={(e) => setForm({ ...form, active: e.target.checked })}
            />
            <span>{t('admin.planActive')}</span>
          </label>
          <label className="checkbox">
            <input
              type="checkbox"
              checked={form.public}
              onChange={(e) => setForm({ ...form, public: e.target.checked })}
            />
            <span>{t('admin.planPublic')}</span>
          </label>
          <fieldset className="panel" style={{ display: 'flex', flexDirection: 'column', gap: 8 }}>
            <legend className="field-label">{t('admin.planFeatures')}</legend>
            <span className="field-hint">{t('admin.featureLimitHint')}</span>
            {features.map((f, i) => (
              <div key={i} className="row" style={{ alignItems: 'flex-end' }}>
                <div className="field" style={{ flex: 2, minWidth: 180 }}>
                  <label htmlFor={'f-key-' + i}>{t('admin.featureKey')}</label>
                  <input
                    id={'f-key-' + i}
                    className="input mono"
                    list="feature-keys"
                    value={f.key}
                    onChange={(e) => setFeatures(features.map((x, j) => (j === i ? { ...x, key: e.target.value } : x)))}
                  />
                </div>
                <div className="field" style={{ flex: 1, minWidth: 100 }}>
                  <label htmlFor={'f-limit-' + i}>{t('admin.featureLimit')}</label>
                  <input
                    id={'f-limit-' + i}
                    className="input"
                    inputMode="numeric"
                    placeholder={t('common.unlimited')}
                    value={f.limit}
                    onChange={(e) =>
                      setFeatures(features.map((x, j) => (j === i ? { ...x, limit: e.target.value } : x)))
                    }
                  />
                </div>
                <button
                  type="button"
                  className="icon-btn"
                  onClick={() => setFeatures(features.filter((_, j) => j !== i))}
                  aria-label={t('admin.removeFeature')}
                  title={t('admin.removeFeature')}
                >
                  <Icon name="trash" />
                </button>
              </div>
            ))}
            <datalist id="feature-keys">
              {FEATURE_KEYS.map((k) => (
                <option key={k} value={k} />
              ))}
            </datalist>
            <div>
              <button
                type="button"
                className="btn btn-sm"
                onClick={() => setFeatures([...features, { key: '', limit: '' }])}
              >
                <Icon name="plus" size={14} />
                {t('admin.addFeature')}
              </button>
            </div>
          </fieldset>
        </fieldset>
      </form>
    </Modal>
  );
}

export function PlansPage() {
  const { t } = useTranslation();
  const locale = useLocale();
  const toast = useToast();
  usePageTitle(t('admin.plansTitle'));
  const [plans, setPlans] = useState<Plan[]>([]);
  const [loading, setLoading] = useState(true);
  const [error, setError] = useState<unknown>(null);
  const [modal, setModal] = useState<{ plan: Plan | null; mode: 'create' | 'edit' | 'duplicate' | 'view' } | null>(
    null,
  );
  const [json, setJson] = useState<Plan | null>(null);

  const load = useCallback(async () => {
    setLoading(true);
    setError(null);
    try {
      setPlans((await adminApi.plans(api, { pageSize: 1000 }))?.items ?? []);
    } catch (e) {
      setError(e);
    } finally {
      setLoading(false);
    }
  }, []);

  useEffect(() => {
    void load();
  }, [load]);

  const columns: Column<Plan>[] = [
    {
      id: 'name',
      header: t('admin.planName'),
      pinned: true,
      sortValue: (p) => p.name,
      render: (p) => <span className="cell-title">{p.name}</span>,
    },
    { id: 'code', header: t('admin.planCode'), sortValue: (p) => p.code, className: 'mono', render: (p) => p.code },
    {
      id: 'price',
      header: t('admin.colPrice'),
      sortValue: (p) => p.priceCents,
      className: 'num',
      render: (p) => formatCurrency(locale, p.priceCents, p.currency),
    },
    {
      id: 'interval',
      header: t('admin.colInterval'),
      render: (p) => (p.interval === 'year' ? t('billing.intervalYear') : t('billing.intervalMonth')),
    },
    { id: 'features', header: t('admin.colFeatures'), className: 'num', render: (p) => p.features.length },
    { id: 'active', header: t('admin.planActive'), render: (p) => <YesNo value={p.active !== false} /> },
    { id: 'public', header: t('admin.colPublic'), render: (p) => <YesNo value={p.public !== false} /> },
  ];

  return (
    <div className="page">
      <PageHeader title={t('admin.plansTitle')} subtitle={t('admin.plansSubtitle')} />
      <DataTable
        tableId="admin-plans"
        caption={t('admin.plansTitle')}
        columns={columns}
        rows={plans}
        rowKey={(p) => p.id}
        loading={loading}
        error={error}
        onRetry={load}
        onRefresh={load}
        onAdd={() => setModal({ plan: null, mode: 'create' })}
        addLabel={t('admin.addPlan')}
        onRowClick={(p) => setModal({ plan: p, mode: 'edit' })}
        rowActions={(p) => [
          { label: t('common.view'), icon: 'eye', onSelect: () => setModal({ plan: p, mode: 'view' }) },
          { label: t('common.edit'), icon: 'edit', onSelect: () => setModal({ plan: p, mode: 'edit' }) },
          { label: t('common.duplicate'), icon: 'copyPlus', onSelect: () => setModal({ plan: p, mode: 'duplicate' }) },
          { label: t('common.viewJson'), icon: 'braces', onSelect: () => setJson(p) },
        ]}
        empty={<EmptyState title={t('table.showingNone')} />}
      />
      {modal ? (
        <PlanModal
          plan={modal.plan}
          mode={modal.mode}
          onClose={() => setModal(null)}
          onSaved={() => {
            toast.success(t('admin.planSaved'));
            void load();
          }}
        />
      ) : null}
      {json ? <JsonViewerModal title={json.name} value={json} onClose={() => setJson(null)} /> : null}
    </div>
  );
}
