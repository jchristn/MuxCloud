import type { MuxModelPricing, MuxPricingModel } from '@/types/mux';

/** One model's prices as typed (strings until saved). */
export interface PricingRow {
  model: string;
  input: string;
  cached: string;
  output: string;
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
  for (const modelId of before.keys()) if (!wanted.has(modelId)) writes.push({ kind: 'delete', modelId });
  return writes;
}
