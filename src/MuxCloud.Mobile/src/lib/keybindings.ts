import type { MuxKeybindingCommand } from '@/types/mux';

/** The one write that changes a command's chord: `set` (`PUT /keybindings/{commandId}`) or `reset` (`DELETE`). */
export type KeybindingWrite = { kind: 'set'; chord: string } | { kind: 'reset' };

/**
 * How to save one command's chord. A blank chord unbinds (`set` with ''); the default chord resets, so the override
 * list stays minimal (mux also drops an override equal to the default).
 */
export function keybindingWrite(chord: string, defaultChord?: string | null): KeybindingWrite {
  const next = normalizeChord(chord);
  return next !== '' && next === normalizeChord(defaultChord ?? '') ? { kind: 'reset' } : { kind: 'set', chord: next };
}

/** Lowercases and trims a chord and the parts around `+`: " Ctrl + K " becomes "ctrl+k". */
export function normalizeChord(chord: string): string {
  return chord
    .split('+')
    .map((x) => x.trim().toLowerCase())
    .filter(Boolean)
    .join('+');
}

/** Commands grouped by category in first-seen order, filtered by a search over title, id, and chords. */
export function groupCommands(items: MuxKeybindingCommand[], query: string): { category: string; items: MuxKeybindingCommand[] }[] {
  const q = query.trim().toLowerCase();
  const groups = new Map<string, MuxKeybindingCommand[]>();
  for (const c of items) {
    const hay = [c.title, c.commandId, c.effectiveChord ?? '', c.defaultChord ?? ''].join(' ').toLowerCase();
    if (q && !hay.includes(q)) continue;
    const key = c.category || '';
    groups.set(key, [...(groups.get(key) ?? []), c]);
  }
  return [...groups].map(([category, list]) => ({ category, items: list }));
}
