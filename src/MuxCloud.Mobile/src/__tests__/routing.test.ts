import {
  capStopNotice,
  conditionSummary,
  emptyRule,
  profileRows,
  routeNotice,
  routingProblems,
  routingRequest,
  spendNotice,
  spendStatus,
  unpricedNotice,
  usd,
  type RouteProfileRow,
} from '@/lib/routing';
import { CHAT_COMMANDS } from '@/lib/chatCommands';
import { SCREENS } from '@/lib/resources';
import { SLASH_SCREENS } from '@/lib/transcript';
import { mobileResources } from '@/i18n/mobile';
import type { MuxWsFrame } from '@/types/mux';

const frame = (o: Record<string, unknown>) => ({ contractVersion: 1, ...o }) as unknown as MuxWsFrame;

describe('usd', () => {
  it('formats like mux: cents, four places under a cent, plain zero', () => {
    expect(usd(1.25)).toBe('$1.25');
    expect(usd(20)).toBe('$20.00');
    expect(usd(0.0042)).toBe('$0.0042');
    expect(usd(0)).toBe('$0.00');
    expect(usd(-0.005)).toBe('$-0.0050');
  });
});

describe('routeNotice', () => {
  it('reads a route_selected frame', () => {
    expect(routeNotice(frame({ eventType: 'route_selected', profile: 'frugal', rule: 'cheap compaction', endpointName: 'haiku', model: 'claude-haiku', callKind: 'compaction' }))).toEqual({
      key: 'mobile.routing.route',
      values: { profile: 'frugal', rule: 'cheap compaction', endpoint: 'haiku', model: 'claude-haiku', warning: '' },
      warning: false,
    });
  });

  it('marks a rule warning', () => {
    const n = routeNotice(frame({ eventType: 'route_selected', profile: 'p', rule: 'rule 2', endpointName: 'main', model: 'm', warning: 'endpoint gone is not configured' }));
    expect(n?.key).toBe('mobile.routing.routeWarning');
    expect(n?.warning).toBe(true);
    expect(n?.values.warning).toBe('endpoint gone is not configured');
  });

  it('ignores other frames and tolerates missing fields', () => {
    expect(routeNotice(frame({ eventType: 'spend_status' }))).toBeNull();
    expect(routeNotice(frame({ eventType: 'route_selected' }))?.values).toEqual({ profile: '', rule: '', endpoint: '', model: '', warning: '' });
  });
});

describe('spendStatus and its notices', () => {
  it('reads the spend and the caps', () => {
    expect(spendStatus(frame({ eventType: 'spend_status', runUsd: 0.5, todayUsd: 3.25, maxRunUsd: 2.5, maxDailyUsd: 20 }))).toEqual({ runUsd: 0.5, todayUsd: 3.25, maxRunUsd: 2.5, maxDailyUsd: 20, unpricedModel: null });
  });

  it('treats a missing, zero, or non-numeric cap as off, and bad amounts as zero', () => {
    expect(spendStatus(frame({ eventType: 'spend_status', runUsd: 'x', todayUsd: NaN, maxRunUsd: 0, maxDailyUsd: 'ten' }))).toEqual({ runUsd: 0, todayUsd: 0, maxRunUsd: null, maxDailyUsd: null, unpricedModel: null });
  });

  it('returns null for other frames', () => {
    expect(spendStatus(frame({ eventType: 'route_selected' }))).toBeNull();
  });

  it('builds the spend line with the off word for an unset cap', () => {
    const line = spendNotice({ runUsd: 0.5, todayUsd: 3.25, maxRunUsd: 2.5, maxDailyUsd: null, unpricedModel: null }, 'none');
    expect(line).toEqual({ key: 'mobile.routing.spend', values: { run: '$0.50', today: '$3.25', runCap: '$2.50', dayCap: 'none' }, warning: false });
  });

  it('warns about an unpriced model only', () => {
    expect(unpricedNotice({ runUsd: 0, todayUsd: 0, maxRunUsd: 1, maxDailyUsd: null, unpricedModel: 'local-llama' })).toEqual({ key: 'mobile.routing.unpriced', values: { model: 'local-llama' }, warning: true });
    expect(unpricedNotice({ runUsd: 0, todayUsd: 0, maxRunUsd: 1, maxDailyUsd: null, unpricedModel: null })).toBeNull();
  });
});

describe('capStopNotice', () => {
  const last = { runUsd: 2.6, todayUsd: 21, maxRunUsd: 2.5, maxDailyUsd: 20, unpricedModel: null };
  const runMsg = 'This run has spent $2.60, reaching the per-run spend cap of $2.50 (limits.maxRunUsd). Stopping before the next model call.';
  const dayMsg = "Today's spend is $21.00, reaching the daily spend cap of $20.00 (limits.maxDailyUsd). Stopping before the next model call.";

  it('names the per-run cap', () => {
    expect(capStopNotice(frame({ eventType: 'error', code: 'spend_cap_reached', errorCode: 'spend_cap_reached', message: runMsg }), last)).toEqual({ key: 'mobile.routing.capRun', values: { spent: '$2.60', cap: '$2.50' }, warning: true });
  });

  it('names the daily cap from the setting in the message', () => {
    expect(capStopNotice(frame({ eventType: 'error', errorCode: 'spend_cap_reached', message: dayMsg }), last)).toEqual({ key: 'mobile.routing.capDaily', values: { spent: '$21.00', cap: '$20.00' }, warning: true });
  });

  it('falls back to the machine message without a spend status, or when the cap is unknown', () => {
    expect(capStopNotice(frame({ eventType: 'error', code: 'spend_cap_reached', message: runMsg }), null)).toEqual({ key: 'mobile.routing.capReached', values: { message: runMsg }, warning: true });
    expect(capStopNotice(frame({ eventType: 'error', errorCode: 'spend_cap_reached', message: dayMsg }), { ...last, maxDailyUsd: null })?.key).toBe('mobile.routing.capReached');
  });

  it('ignores other errors and frames', () => {
    expect(capStopNotice(frame({ eventType: 'error', errorCode: 'budget_exceeded', message: 'tokens' }), last)).toBeNull();
    expect(capStopNotice(frame({ eventType: 'spend_status', errorCode: 'spend_cap_reached' }), last)).toBeNull();
  });
});

describe('routing editor rows', () => {
  const profiles = [
    {
      name: 'frugal',
      description: 'cheap first',
      rules: [
        { name: 'cheap compaction', when: { callKind: 'compaction' }, endpoint: 'haiku' },
        { when: { subagent: 'explore*', mode: 'PLAN' }, endpoint: 'haiku' },
        { when: { spendTodayAboveUsd: 10, contextAbovePercent: 80 }, endpoint: 'haiku' },
        { endpoint: 'sonnet' },
      ],
    },
  ];

  it('reads profiles into editable rows, normalizing case and ignoring unknown values', () => {
    const rows = profileRows([...profiles, { name: 'odd', rules: [{ when: { mode: 'weird', callKind: 'other' }, endpoint: 'x' }] }]);
    expect(rows[0].rules[0]).toEqual({ name: 'cheap compaction', mode: '', callKind: 'compaction', subagent: '', contextAbovePercent: '', spendTodayAboveUsd: '', endpoint: 'haiku' });
    expect(rows[0].rules[1].mode).toBe('plan');
    expect(rows[0].rules[2]).toMatchObject({ spendTodayAboveUsd: '10', contextAbovePercent: '80' });
    expect(rows[1]).toEqual({ name: 'odd', description: '', rules: [{ name: '', mode: '', callKind: '', subagent: '', contextAbovePercent: '', spendTodayAboveUsd: '', endpoint: 'x' }] });
  });

  it('round-trips through the PUT body without changing the rules', () => {
    const body = routingRequest(profileRows(profiles), 'frugal');
    expect(body).toEqual({ activeProfile: 'frugal', profiles: [{ ...profiles[0], rules: [profiles[0].rules[0], { when: { mode: 'plan', subagent: 'explore*' }, endpoint: 'haiku' }, profiles[0].rules[2], profiles[0].rules[3]] }] });
  });

  it('trims, drops unset conditions, accepts a decimal comma, and turns a missing active profile into off', () => {
    const rows: RouteProfileRow[] = [{ name: ' p1 ', description: ' ', rules: [{ ...emptyRule(' sonnet '), name: ' ', spendTodayAboveUsd: '2,5', subagent: '  ' }] }];
    expect(routingRequest(rows, 'gone')).toEqual({ activeProfile: null, profiles: [{ name: 'p1', description: null, rules: [{ endpoint: 'sonnet', when: { spendTodayAboveUsd: 2.5 } }] }] });
    expect(routingRequest(rows, 'P1').activeProfile).toBe('P1');
    expect(routingRequest(rows, null).activeProfile).toBeNull();
    expect(routingRequest([], 'p1')).toEqual({ activeProfile: null, profiles: [] });
  });

  it('reports each kind of problem once', () => {
    const bad: RouteProfileRow[] = [
      { name: '', description: '', rules: [{ ...emptyRule(''), subagent: 'a||b', contextAbovePercent: '101', spendTodayAboveUsd: '-1' }, emptyRule('')] },
      { name: 'Same', description: '', rules: [{ ...emptyRule('x'), contextAbovePercent: 'abc', spendTodayAboveUsd: 'z' }] },
      { name: 'same', description: '', rules: [] },
    ];
    expect(routingProblems(bad).sort()).toEqual(
      ['mobile.routing.errContext', 'mobile.routing.errEndpoint', 'mobile.routing.errProfileDuplicate', 'mobile.routing.errProfileName', 'mobile.routing.errSpend', 'mobile.routing.errSubagent'].sort(),
    );
    expect(routingProblems(profileRows(profiles))).toEqual([]);
    expect(routingProblems([{ name: 'p', description: '', rules: [{ ...emptyRule('e'), contextAbovePercent: '1', spendTodayAboveUsd: '0' }] }])).toEqual([]);
    expect(routingProblems([{ name: 'p', description: '', rules: [{ ...emptyRule('e'), contextAbovePercent: '0' }] }])).toEqual(['mobile.routing.errContext']);
  });

  it('summarizes conditions like the terminal /routing list', () => {
    const rows = profileRows(profiles)[0].rules;
    expect(conditionSummary(rows[0], 'every call')).toBe('callKind=compaction');
    expect(conditionSummary(rows[1], 'every call')).toBe('mode=plan, subagent=explore*');
    expect(conditionSummary(rows[2], 'every call')).toBe('context>80%, spendToday>$10.00');
    expect(conditionSummary(rows[3], 'every call')).toBe('every call');
  });
});

describe('routing wiring', () => {
  it('lists the routing screen, the /routing command, and its shortcut', () => {
    expect(SCREENS).toContain('routing');
    expect(CHAT_COMMANDS.some((c) => c.command === 'routing')).toBe(true);
    expect(SLASH_SCREENS.routing).toBe('routing');
  });

  it('has every routing string, with the same placeholders, in every locale', () => {
    const en = mobileResources.en as unknown as { routing: Record<string, string>; manage: Record<string, string>; cmd: Record<string, string> };
    const holes = (s: string) => (s.match(/\{\{\w+\}\}/g) ?? []).sort().join(',');
    for (const [locale, catalog] of Object.entries(mobileResources)) {
      const c = catalog as unknown as typeof en;
      expect(c.manage.routing).toBeTruthy();
      expect(c.manage.routingIntro).toBeTruthy();
      expect(c.cmd.routing).toBeTruthy();
      for (const [key, value] of Object.entries(en.routing)) {
        expect([locale, key, typeof c.routing[key]]).toEqual([locale, key, 'string']);
        expect([locale, key, holes(c.routing[key])]).toEqual([locale, key, holes(value)]);
      }
      if (locale !== 'en' && !locale.startsWith('qps')) {
        // Translated, not copied: the stop lines differ from English.
        expect([locale, c.routing.capRun]).not.toEqual([locale, en.routing.capRun]);
        expect([locale, c.routing.spend]).not.toEqual([locale, en.routing.spend]);
      }
    }
  });
});
