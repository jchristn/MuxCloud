import { copyId } from '@/lib/palettes';
import { pricingRows, pricingWrites } from '@/lib/pricing';
import { filterConversations, mergeConversations } from '@/lib/sessions';
import type { MuxSessionSummary } from '@/types/mux';

describe('palettes', () => {
  it('names a custom copy of a built-in with an unused id', () => {
    expect(copyId('dark', ['dark', 'light'])).toBe('dark-custom');
    expect(copyId('dark', ['dark', 'Dark-Custom', 'dark-custom-2'])).toBe('dark-custom-3');
  });
});

describe('pricing', () => {
  const stored = [
    { modelId: 'a', inputPerMTok: 1, cachedInputPerMTok: 0.5, outputPerMTok: 2 },
    { modelId: 'b', inputPerMTok: 3, cachedInputPerMTok: 0, outputPerMTok: 4 },
  ];

  it('turns stored prices into editable rows', () => {
    expect(pricingRows(stored)[0]).toEqual({ model: 'a', input: '1', cached: '0.5', output: '2' });
  });

  it('sets changed and new models, deletes removed ones, and leaves the rest alone', () => {
    const rows = [
      ...pricingRows(stored).filter((r) => r.model !== 'b'),
      { model: ' c ', input: '5', cached: '', output: 'x' },
      { model: '', input: '9', cached: '9', output: '9' },
    ];
    rows[0] = { ...rows[0] };
    expect(pricingWrites(stored, rows)).toEqual([
      { kind: 'set', modelId: 'c', prices: { inputPerMTok: 5, cachedInputPerMTok: 0, outputPerMTok: 0 } },
      { kind: 'delete', modelId: 'b' },
    ]);
    expect(pricingWrites(stored, [{ model: 'a', input: '1.5', cached: '0.5', output: '2' }, ...pricingRows(stored).slice(1)])).toEqual([
      { kind: 'set', modelId: 'a', prices: { inputPerMTok: 1.5, cachedInputPerMTok: 0.5, outputPerMTok: 2 } },
    ]);
  });
});

describe('conversations across machines', () => {
  const machine = (id: string) => ({ id, name: 'Machine ' + id }) as never;
  const session = (id: string, updatedUtc: string, title = id): MuxSessionSummary => ({ id, title, updatedUtc, labels: ['bug'] }) as MuxSessionSummary;

  it('merges newest first and filters by machine and text', () => {
    const rows = mergeConversations([
      { machine: machine('m1'), sessions: [session('a', '2026-01-01T00:00:00Z'), session('b', '2026-01-03T00:00:00Z', 'Fix login')], errorCode: null },
      { machine: machine('m2'), sessions: null, errorCode: 'MachineOffline' },
      { machine: machine('m3'), sessions: [session('c', '2026-01-02T00:00:00Z')], errorCode: null },
    ]);
    expect(rows.map((r) => r.key)).toEqual(['m1/b', 'm3/c', 'm1/a']);
    expect(filterConversations(rows, 'm3', '').map((r) => r.key)).toEqual(['m3/c']);
    expect(filterConversations(rows, '', 'login').map((r) => r.key)).toEqual(['m1/b']);
    expect(filterConversations(rows, '', 'machine m1')).toHaveLength(2);
  });
});
