import type { Turn } from '@/lib/transcript';

let turnSeq = 0;

/** A key for a turn created on this device (a sent prompt, a streamed reply, a local note). */
export const nextKey = (): string => 'live' + ++turnSeq;

/** A local note in the transcript: shown, never sent to the model. */
export function noteTurn(content: string, warning = false): Turn {
  return warning ? { key: nextKey(), role: 'system', content, tools: [], displayOnly: true, error: true } : { key: nextKey(), role: 'system', content, tools: [], displayOnly: true };
}

/** A local markdown answer in the transcript (command output). */
export function answerTurn(content: string): Turn {
  return { key: nextKey(), role: 'assistant', content, tools: [] };
}
