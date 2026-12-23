import type { MuxWsFrame } from '@/types/mux';

/** The i18n key and values for a routing or spend notice line. */
export interface RoutingNoticeText {
  key: string;
  values: Record<string, string>;
  /** True when the line reports a problem (a rule warning, an unpriced model, a spend cap stop). */
  warning: boolean;
}

/** The spend a `spend_status` frame reports (mux 3.1, while a spend cap is set). */
export interface SpendStatus {
  runUsd: number;
  todayUsd: number;
  maxRunUsd: number | null;
  maxDailyUsd: number | null;
  unpricedModel: string | null;
}

type Obj = Record<string, unknown>;
const str = (v: unknown) => (typeof v === 'string' ? v : '');
const num = (v: unknown) => (typeof v === 'number' && Number.isFinite(v) ? v : 0);
const cap = (v: unknown) => (typeof v === 'number' && Number.isFinite(v) && v > 0 ? v : null);

/** US dollars as mux writes them: cents, or four places for a fraction of a cent (`$1.25`, `$0.0042`). */
export function usd(value: number): string {
  return '$' + value.toFixed(value !== 0 && Math.abs(value) < 0.01 ? 4 : 2);
}

/** The notice for a `route_selected` frame (a routing rule sent the next model call elsewhere), or null for any other. */
export function routeNotice(frame: MuxWsFrame): RoutingNoticeText | null {
  const o = frame as unknown as Obj;
  if (o.eventType !== 'route_selected') return null;
  const values = { profile: str(o.profile), rule: str(o.rule), endpoint: str(o.endpointName), model: str(o.model), warning: str(o.warning) };
  return values.warning
    ? { key: 'mobile.routing.routeWarning', values, warning: true }
    : { key: 'mobile.routing.route', values, warning: false };
}

/** The spend a `spend_status` frame carries, or null for any other frame. Missing caps read as off. */
export function spendStatus(frame: MuxWsFrame): SpendStatus | null {
  const o = frame as unknown as Obj;
  if (o.eventType !== 'spend_status') return null;
  return { runUsd: num(o.runUsd), todayUsd: num(o.todayUsd), maxRunUsd: cap(o.maxRunUsd), maxDailyUsd: cap(o.maxDailyUsd), unpricedModel: str(o.unpricedModel) || null };
}

/**
 * The spend line for a turn: this run's and today's spend against each cap that is set. `off` is the localized word
 * for a cap that is not set.
 */
export function spendNotice(spend: SpendStatus, off: string): RoutingNoticeText {
  return {
    key: 'mobile.routing.spend',
    values: {
      run: usd(spend.runUsd),
      today: usd(spend.todayUsd),
      runCap: spend.maxRunUsd === null ? off : usd(spend.maxRunUsd),
      dayCap: spend.maxDailyUsd === null ? off : usd(spend.maxDailyUsd),
    },
    warning: false,
  };
}

/** The notice for a model with no price (its calls count as $0 toward the caps), or null when every model is priced. */
export function unpricedNotice(spend: SpendStatus): RoutingNoticeText | null {
  return spend.unpricedModel ? { key: 'mobile.routing.unpriced', values: { model: spend.unpricedModel }, warning: true } : null;
}

/**
 * The notice for a run that stopped at a spend cap (an `error` frame with errorCode `spend_cap_reached`; the run ends
 * with status `budget_exceeded`), or null for any other frame. The daily cap is told apart by the setting mux names in
 * its message; `last` is the run's latest spend, for the amounts.
 */
export function capStopNotice(frame: MuxWsFrame, last: SpendStatus | null): RoutingNoticeText | null {
  const o = frame as unknown as Obj;
  if (o.eventType !== 'error' || (str(o.errorCode) || str(o.code)) !== 'spend_cap_reached') return null;
  const message = str(o.message);
  if (message.includes('maxDailyUsd')) {
    return last && last.maxDailyUsd !== null
      ? { key: 'mobile.routing.capDaily', values: { spent: usd(last.todayUsd), cap: usd(last.maxDailyUsd) }, warning: true }
      : { key: 'mobile.routing.capReached', values: { message }, warning: true };
  }
  return last && last.maxRunUsd !== null
    ? { key: 'mobile.routing.capRun', values: { spent: usd(last.runUsd), cap: usd(last.maxRunUsd) }, warning: true }
    : { key: 'mobile.routing.capReached', values: { message }, warning: true };
}

/** The call kinds a routing rule can match, in the order the editor offers them. */
export const CALL_KINDS = ['main', 'compaction', 'summary', 'title'] as const;

/** The modes a routing rule can match. */
export const ROUTE_MODES = ['plan', 'normal'] as const;

/** A routing rule's conditions as the machine stores them. */
export interface RouteWhen {
  mode?: string | null;
  subagent?: string | null;
  callKind?: string | null;
  contextAbovePercent?: number | null;
  spendTodayAboveUsd?: number | null;
}

/** A routing rule as the machine stores it. */
export interface RouteRule {
  name?: string | null;
  when?: RouteWhen;
  endpoint: string;
}

/** A routing profile as the machine stores it. */
export interface RouteProfile {
  name: string;
  description?: string | null;
  rules: RouteRule[];
}

/** One rule as typed in the editor: every field is text, `''` meaning not set. */
export interface RouteRuleRow {
  name: string;
  mode: '' | 'plan' | 'normal';
  callKind: '' | (typeof CALL_KINDS)[number];
  subagent: string;
  contextAbovePercent: string;
  spendTodayAboveUsd: string;
  endpoint: string;
}

/** One profile as typed in the editor. */
export interface RouteProfileRow {
  name: string;
  description: string;
  rules: RouteRuleRow[];
}

const pick = <T extends string>(allowed: readonly T[], v: unknown): T | '' => {
  const s = str(v).toLowerCase();
  return (allowed as readonly string[]).includes(s) ? (s as T) : '';
};
const numText = (v: unknown) => (typeof v === 'number' && Number.isFinite(v) ? String(v) : '');

/** Editable rows for the machine's routing profiles. */
export function profileRows(profiles: RouteProfile[]): RouteProfileRow[] {
  return profiles.map((p) => ({
    name: p.name ?? '',
    description: p.description ?? '',
    rules: (p.rules ?? []).map((r) => ({
      name: r.name ?? '',
      mode: pick(ROUTE_MODES, r.when?.mode),
      callKind: pick(CALL_KINDS, r.when?.callKind),
      subagent: r.when?.subagent ?? '',
      contextAbovePercent: numText(r.when?.contextAbovePercent),
      spendTodayAboveUsd: numText(r.when?.spendTodayAboveUsd),
      endpoint: r.endpoint ?? '',
    })),
  }));
}

/** A new, empty rule that sends every call to `endpoint`. */
export function emptyRule(endpoint: string): RouteRuleRow {
  return { name: '', mode: '', callKind: '', subagent: '', contextAbovePercent: '', spendTodayAboveUsd: '', endpoint };
}

const parseNum = (text: string): number | null => {
  const v = Number(text.trim().replace(',', '.'));
  return text.trim() && Number.isFinite(v) ? v : null;
};

/** The problems with the edited profiles, as i18n keys (empty when the profiles can be saved). */
export function routingProblems(rows: RouteProfileRow[]): string[] {
  const problems = new Set<string>();
  const names = new Set<string>();
  for (const p of rows) {
    const name = p.name.trim().toLowerCase();
    if (!name) problems.add('mobile.routing.errProfileName');
    else if (names.has(name)) problems.add('mobile.routing.errProfileDuplicate');
    names.add(name);
    for (const r of p.rules) {
      if (!r.endpoint.trim()) problems.add('mobile.routing.errEndpoint');
      if (r.subagent.trim() && r.subagent.split('|').some((part) => !part.trim())) problems.add('mobile.routing.errSubagent');
      const ctx = parseNum(r.contextAbovePercent);
      if (r.contextAbovePercent.trim() && (ctx === null || ctx < 1 || ctx > 100)) problems.add('mobile.routing.errContext');
      const spend = parseNum(r.spendTodayAboveUsd);
      if (r.spendTodayAboveUsd.trim() && (spend === null || spend < 0)) problems.add('mobile.routing.errSpend');
    }
  }
  return [...problems];
}

/**
 * The `PUT /settings/routing` body: names trimmed, unset conditions left out (a rule without any is a catch-all), and
 * an active profile that no longer exists turned into null (routing off).
 */
export function routingRequest(rows: RouteProfileRow[], activeProfile: string | null): { activeProfile: string | null; profiles: RouteProfile[] } {
  const profiles = rows.map((p) => ({
    name: p.name.trim(),
    description: p.description.trim() || null,
    rules: p.rules.map((r) => {
      const when: RouteWhen = {};
      if (r.mode) when.mode = r.mode;
      if (r.callKind) when.callKind = r.callKind;
      if (r.subagent.trim()) when.subagent = r.subagent.trim();
      const ctx = parseNum(r.contextAbovePercent);
      if (ctx !== null) when.contextAbovePercent = ctx;
      const spend = parseNum(r.spendTodayAboveUsd);
      if (spend !== null) when.spendTodayAboveUsd = spend;
      const rule: RouteRule = { endpoint: r.endpoint.trim() };
      if (r.name.trim()) rule.name = r.name.trim();
      if (Object.keys(when).length > 0) rule.when = when;
      return rule;
    }),
  }));
  const active = activeProfile && profiles.some((p) => p.name.toLowerCase() === activeProfile.toLowerCase()) ? activeProfile : null;
  return { activeProfile: active, profiles };
}

/**
 * A short summary of a rule's conditions in the form the terminal's /routing list uses (`mode=plan, callKind=title`),
 * or `catchAll` (the localized "every call") when it has none.
 */
export function conditionSummary(r: RouteRuleRow, catchAll: string): string {
  const parts: string[] = [];
  if (r.mode) parts.push('mode=' + r.mode);
  if (r.subagent.trim()) parts.push('subagent=' + r.subagent.trim());
  if (r.callKind) parts.push('callKind=' + r.callKind);
  const ctx = parseNum(r.contextAbovePercent);
  if (ctx !== null) parts.push('context>' + ctx + '%');
  const spend = parseNum(r.spendTodayAboveUsd);
  if (spend !== null) parts.push('spendToday>' + usd(spend));
  return parts.length > 0 ? parts.join(', ') : catchAll;
}
