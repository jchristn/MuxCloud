import { ApiError, relayError } from '@dashboard/api';
import { turnsFromDetail, type Turn } from '@/lib/transcript';
import type { MuxChatMessage, MuxSessionDetail } from '@/types/mux';

/** The parts of `POST /sessions/{id}/retry`'s reply (mux 3.1) the chat uses. */
export interface RetryReply {
  prompt: string;
  isRepository: boolean;
  filesRestored: boolean;
  filesSkipped: boolean;
  messages: MuxChatMessage[];
}

/** The i18n key of the note shown after a retry rewound the conversation, or null when there is nothing to add. */
export function retryNoticeKey(reply: Pick<RetryReply, 'isRepository' | 'filesRestored' | 'filesSkipped'>): string | null {
  if (!reply.isRepository) return 'mobile.chat.retryConversationOnly';
  if (reply.filesRestored) return 'mobile.chat.retryFiles';
  if (reply.filesSkipped) return 'mobile.chat.retrySkipped';
  return null;
}

/** The transcript after a retry: the shorter conversation the machine returned, as display turns. */
export function turnsAfterRetry(detail: MuxSessionDetail | null, messages: MuxChatMessage[]): Turn[] {
  const base = detail ?? ({ id: '', title: '', endpointName: '', model: '', labels: [], tags: [], workingDirectory: '', messages: [] } as unknown as MuxSessionDetail);
  return turnsFromDetail({ ...base, messages });
}

/**
 * The i18n key for a retry that failed with an expected answer: 409 (a run is in progress, or no turn to retry), or 404
 * and 405 (an unknown conversation, or a mux without the retry route: both read as "update mux"). Null for anything
 * else, which is shown as an error.
 */
export function retryFailureKey(error: unknown): string | null {
  const e = relayError(error);
  if (!(e instanceof ApiError)) return null;
  if (e.status === 409) return /progress|running/i.test(e.message) ? 'mobile.chat.retryBusy' : 'mobile.chat.retryNothing';
  if (e.status === 404 || e.status === 405) return 'mobile.common.unsupported';
  return null;
}

/** How long after this screen's own retry its rewind events are its own echo, in milliseconds. */
export const OWN_REWIND_WINDOW_MS = 10000;

/**
 * True when a `session_rewound` frame should reload the transcript: a rewind from another surface while this screen
 * streams nothing. This screen's own retry already shows the rewound transcript, so its echo is skipped.
 */
export function reloadOnRewind(streaming: boolean, ownRewindAt: number, now: number): boolean {
  return !streaming && now - ownRewindAt >= OWN_REWIND_WINDOW_MS;
}
