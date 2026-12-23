import type { MuxModelPricing, MuxPricingModel } from '@/types/mux';

/** One model's prices as typed (strings until saved). */
export interface PricingRow {
  model: string;
  input: string;
  cached: string;
  output: string;
  /**
   * Where the price comes from (mux 3.1): `default`, `file`, `override`, or `provider`; undefined on a new row or an
   * older mux, where every listed price is stored in pricing.json.
   */
  origin?: string;
  /** For a provider price: the provider's name for the model. */
  upstream?: string;
}

/** True when a row can be deleted: a new row, an older mux, or a price stored in pricing.json. */
export function canDeletePricing(row: Pick<PricingRow, 'origin'>): boolean {
  return !row.origin || row.origin === 'file' || row.origin === 'override';
}

/** The i18n key for a row's origin badge, or null when there is none to show. */
export function originKey(origin: string | undefined): string | null {
  return origin === 'default' || origin === 'file' || origin === 'override' || origin === 'provider' ? 'mobile.pricing.origin.' + origin : null;
}

/** The writes that turn the stored table into the edited rows: `PUT /pricing/models/{modelId}` or `DELETE`. */
export type PricingWrite = { kind: 'set'; modelId: string; prices: MuxPricingModel } | { kind: 'delete'; modelId: string };

/** Editable rows for the stored prices. */
export function pricingRows(stored: MuxModelPricing[]): PricingRow[] {
  return stored.map((p) => ({
    model: p.modelId,
    input: String(p.inputPerMTok ?? 0),
    cached: String(p.cachedInputPerMTok ?? 0),
    output: String(p.outputPerMTok ?? 0),
    origin: p.origin ?? undefined,
    upstream: p.upstream ?? undefined,
  }));
}

/**
 * The per-model writes for an edited table (mux 3.0 changes one model at a time): new and changed models are set,
 * models no longer listed are deleted, unchanged ones are left alone. Blank model names are skipped; the last row wins
 * for a name typed twice.
 */
export function pricingWrites(stored: MuxModelPricing[], rows: PricingRow[]): PricingWrite[] {
  const wanted = new Map<string, MuxPricingModel>();
  for (const r of rows) {
    const id = r.model.trim();
    if (id) wanted.set(id, { inputPerMTok: Number(r.input) || 0, cachedInputPerMTok: Number(r.cached) || 0, outputPerMTok: Number(r.output) || 0 });
  }
  const before = new Map(stored.map((p) => [p.modelId, p]));
  const writes: PricingWrite[] = [];
  for (const [modelId, prices] of wanted) {
    const old = before.get(modelId);
    const same =
      old && old.inputPerMTok === prices.inputPerMTok && old.cachedInputPerMTok === prices.cachedInputPerMTok && old.outputPerMTok === prices.outputPerMTok;
    if (!same) writes.push({ kind: 'set', modelId, prices });
  }
  // Only prices stored in pricing.json can be deleted; a built-in or provider price that left the list stays (the
  // machine answers 404 for it).
  for (const [modelId, old] of before) if (!wanted.has(modelId) && canDeletePricing({ origin: old.origin ?? undefined })) writes.push({ kind: 'delete', modelId });
  return writes;
}

/** The parts of `GET /pricing/source` (mux 3.1) the pricing screen shows. */
export interface PricingSourceView {
  source: string;
  displayName: string;
  remote: boolean;
  usingFallback: boolean;
  modelCount: number;
  providerModelCount: number;
  overrideCount: number;
  fetchedUtc?: string | null;
  stale: boolean;
  refreshing: boolean;
  lastError?: string | null;
}

/** The notices for a price source, most important first: refresh error, fallback in use, stale prices. */
export function sourceNotices(s: Pick<PricingSourceView, 'remote' | 'usingFallback' | 'stale' | 'lastError'>): { key: string; tone: 'warning' | 'danger'; values?: Record<string, string> }[] {
  const out: { key: string; tone: 'warning' | 'danger'; values?: Record<string, string> }[] = [];
  if (s.lastError) out.push({ key: 'mobile.pricing.lastError', tone: 'danger', values: { message: s.lastError } });
  if (s.usingFallback) out.push({ key: 'mobile.pricing.usingFallback', tone: 'warning' });
  if (s.remote && s.stale) out.push({ key: 'mobile.pricing.stale', tone: 'warning' });
  return out;
}
