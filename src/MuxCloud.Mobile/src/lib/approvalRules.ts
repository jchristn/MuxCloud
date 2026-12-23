/** An approval rule as the machine stores it (mux 3.1 `GET /settings/approval-rules`). */
export interface ApprovalRule {
  tool: string;
  pattern?: string | null;
  action: string;
  hard: boolean;
  description?: string | null;
  source?: string;
  applied?: boolean;
}

/** One rule as typed in the editor. */
export interface RuleRow {
  tool: string;
  pattern: string;
  action: 'allow' | 'ask' | 'deny';
  hard: boolean;
  description: string;
}

/** The actions a rule can take, in the order the editor offers them. */
export const RULE_ACTIONS: RuleRow['action'][] = ['allow', 'ask', 'deny'];

function action(value: string | null | undefined): RuleRow['action'] {
  const v = (value ?? '').toLowerCase();
  return v === 'allow' || v === 'deny' ? v : v === 'hard-deny' ? 'deny' : 'ask';
}

/** Editable rows for the user's rules. */
export function ruleRows(rules: ApprovalRule[]): RuleRow[] {
  return rules.map((r) => ({
    tool: r.tool ?? '',
    pattern: r.pattern ?? '',
    action: action(r.action),
    hard: !!r.hard || (r.action ?? '').toLowerCase() === 'hard-deny',
    description: r.description ?? '',
  }));
}

/**
 * The `PUT /settings/approval-rules` body for the edited rows: rows with no tool are dropped, blank patterns and
 * descriptions are sent as null, and `hard` applies to deny rules only.
 */
export function rulesRequest(rows: RuleRow[]): { rules: ApprovalRule[] } {
  return {
    rules: rows
      .filter((r) => r.tool.trim().length > 0)
      .map((r) => ({
        tool: r.tool.trim(),
        pattern: r.pattern.trim() || null,
        action: r.action,
        hard: r.action === 'deny' && r.hard,
        description: r.description.trim() || null,
      })),
  };
}

/** The rows with the row at `index` moved one place up (-1) or down (+1); unchanged at either end. */
export function moveRow<T>(rows: T[], index: number, delta: -1 | 1): T[] {
  const to = index + delta;
  if (index < 0 || index >= rows.length || to < 0 || to >= rows.length) return rows;
  const next = [...rows];
  [next[index], next[to]] = [next[to], next[index]];
  return next;
}

/** A one-line summary of a rule, as the list shows it: `deny run_process "rm -rf *" (hard)`. */
export function ruleSummary(rule: Pick<ApprovalRule, 'tool' | 'pattern' | 'action' | 'hard'>): string {
  const pattern = rule.pattern ? ' "' + rule.pattern + '"' : '';
  return action(rule.action) + ' ' + rule.tool + pattern + (rule.hard ? ' (hard)' : '');
}

/** A rule-saving answer offered on an approval card (mux 3.1), with its label key and values. */
export interface RuleChoice {
  decision: 'always-tool' | `always-pattern:${string}`;
  labelKey: string;
  values: Record<string, string>;
  testID: string;
}

/**
 * The rule-saving answers for an approval: "Always allow {tool}" (saves an allow rule for the tool), and when the
 * machine suggested a pattern, "Always allow {pattern}" (saves it with that pattern). None for an unnamed tool, or for a
 * machine whose mux predates approval rules (it would read those answers as a denial).
 */
export function ruleChoices(approval: { toolName: string; suggestedPattern?: string; rulesSupported?: boolean }): RuleChoice[] {
  if (!approval.toolName || !approval.rulesSupported) return [];
  const list: RuleChoice[] = [
    { decision: 'always-tool', labelKey: 'mobile.approval.alwaysTool', values: { tool: approval.toolName }, testID: 'approve-always-tool' },
  ];
  const pattern = approval.suggestedPattern?.trim();
  if (pattern)
    list.push({ decision: `always-pattern:${pattern}`, labelKey: 'mobile.approval.alwaysPattern', values: { pattern }, testID: 'approve-always-pattern' });
  return list;
}
