import { groupCommands, keybindingWrite, normalizeChord } from '@/lib/keybindings';

describe('keybindings', () => {
  it('normalizes chords', () => {
    expect(normalizeChord(' Ctrl + K ')).toBe('ctrl+k');
    expect(normalizeChord('')).toBe('');
  });

  it('sets a chord, unbinds with a blank one, and resets with the default', () => {
    expect(keybindingWrite('Alt+C', 'ctrl+c')).toEqual({ kind: 'set', chord: 'alt+c' });
    expect(keybindingWrite('', 'ctrl+a')).toEqual({ kind: 'set', chord: '' });
    expect(keybindingWrite('CTRL+A', 'ctrl+a')).toEqual({ kind: 'reset' });
  });

  it('groups by category and filters', () => {
    const items = [
      { commandId: 'mux.save', title: 'Save session', category: 'Session', defaultChord: 'ctrl+s', effectiveChord: 'ctrl+s', overridden: false },
      { commandId: 'mux.new', title: 'New chat', category: 'Session', defaultChord: 'ctrl+n', effectiveChord: null, overridden: true },
      { commandId: 'mux.find', title: 'Find', category: 'Edit', defaultChord: 'ctrl+f', effectiveChord: 'ctrl+f', overridden: false },
    ];
    expect(groupCommands(items, '').map((g) => [g.category, g.items.length])).toEqual([
      ['Session', 2],
      ['Edit', 1],
    ]);
    expect(groupCommands(items, 'ctrl+f').map((g) => g.category)).toEqual(['Edit']);
  });
});
