import type { Machine } from '@dashboard/types';

/** The first mux release this app works with (ENDPOINT_SYNC_PLAN.md D9: 3.0 clients require Mux 3.0 machines). */
export const MIN_MUX_MAJOR = 3;

/** The major version of a mux version string such as `3.0.0`, `v2.1.4`, or `3.0.0-alpha.2`; null when unreadable. */
export function majorVersion(version: string | null | undefined): number | null {
  const match = /^\s*v?(\d+)(?:\.|$|-|\+)/i.exec(version ?? '');
  return match ? Number(match[1]) : null;
}

/**
 * True when the machine last reported a mux older than 3.0 (by its version, or a tunnel protocol below 3). Such a
 * machine cannot connect to this Mux Cloud until mux is updated, and the app does not offer its conversations. A
 * machine that never reported either is not flagged.
 */
export function needsMuxUpdate(machine: Pick<Machine, 'muxVersion' | 'protocolVersion'>): boolean {
  const major = majorVersion(machine.muxVersion);
  if (major !== null && major < MIN_MUX_MAJOR) return true;
  return typeof machine.protocolVersion === 'number' && machine.protocolVersion > 0 && machine.protocolVersion < MIN_MUX_MAJOR;
}
