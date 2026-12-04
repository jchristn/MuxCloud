import { relayPath, type ApiClient } from '@dashboard/api';
import type { SseMessage } from '@mux/sdk/rest';
import { streamSse, type SseHandle, type XhrLike } from '@/lib/sseTransport';
import { questionFrom } from '@/lib/questions';
import { approvalFromFrame, type PendingApproval } from '@/lib/transcript';
import type { MuxAttachments, MuxChatRequest, MuxCompaction, MuxErrorResponse, MuxQuestion, MuxTurnCompleted, MuxWsFrame } from '@/types/mux';

/**
 * Typed events of `POST /v3.0/api/chat/stream` (mux WEBSOCKETS_API.md section 8a). Run envelopes the screen needs no
 * special handling for (`assistant_text`, `tool_call_completed`, `run_completed`, a run's non-terminal `error`, ...)
 * arrive as `run_frame`, the same frame a `/v3.0/ws` subscriber gets, so one function applies both.
 */
export type ChatStreamEvent =
  | { type: 'run_accepted'; runId: string; sessionId: string }
  | { type: 'attachments_resolved'; attachments: MuxAttachments }
  | { type: 'approval_requested'; approval: PendingApproval }
  | { type: 'ask_user'; question: MuxQuestion }
  | { type: 'plan_proposed'; plan: unknown; steps: string[]; text: string; executionPrompt: string }
  | { type: 'context_compacted'; compaction: MuxCompaction }
  | { type: 'run_frame'; frame: MuxWsFrame }
  | { type: 'turn_completed'; reply: MuxTurnCompleted }
  | { type: 'run_canceled'; runId: string; sessionId: string }
  | { type: 'error'; code: string; message: string; requestId?: string };

type Obj = Record<string, unknown>;
const str = (v: unknown) => (typeof v === 'string' ? v : '');
const num = (v: unknown) => (typeof v === 'number' && Number.isFinite(v) ? v : 0);

/** The attachments a prompt's `@path` mentions resolved to (`attachments_resolved`). */
function attachmentsFrom(o: Obj): MuxAttachments {
  return {
    attached: Array.isArray(o.attached) ? (o.attached as MuxAttachments['attached']) : [],
    skipped: Array.isArray(o.skipped) ? (o.skipped as MuxAttachments['skipped']) : [],
    notes: Array.isArray(o.notes) ? (o.notes as string[]) : [],
    totalBytes: num(o.totalBytes),
  };
}

/**
 * Map one server-sent event to a typed chat event. Every payload is a camelCase JSON object carrying its own
 * `eventType`; anything else (not JSON, not an object, an unknown chat event without `contractVersion`) returns null.
 */
export function toChatEvent(event: SseMessage): ChatStreamEvent | null {
  let data: unknown;
  try {
    data = JSON.parse(event.data);
  } catch {
    return null;
  }
  if (!data || typeof data !== 'object' || Array.isArray(data)) return null;
  const o = data as Obj;
  switch (event.event) {
    case 'run_accepted':
      return { type: 'run_accepted', runId: str(o.runId), sessionId: str(o.sessionId) };
    case 'attachments_resolved':
      return { type: 'attachments_resolved', attachments: attachmentsFrom(o) };
    case 'approval_requested': {
      const approval = approvalFromFrame(o as unknown as MuxWsFrame, Date.now());
      return approval ? { type: 'approval_requested', approval } : null;
    }
    case 'ask_user': {
      const question = questionFrom(o, Date.now());
      return question ? { type: 'ask_user', question } : null;
    }
    case 'plan_proposed':
      return {
        type: 'plan_proposed',
        plan: o.plan,
        steps: Array.isArray(o.steps) ? o.steps.map(String) : [],
        text: str(o.text),
        executionPrompt: str(o.executionPrompt),
      };
    case 'context_compacted':
      return { type: 'context_compacted', compaction: o as unknown as MuxCompaction };
    case 'turn_completed':
      return { type: 'turn_completed', reply: o as unknown as MuxTurnCompleted };
    case 'run_canceled':
      return { type: 'run_canceled', runId: str(o.runId), sessionId: str(o.sessionId) };
    case 'error':
      // A run's error envelope carries contractVersion and the run goes on; the stream's own error is an ErrorResponse.
      if (o.contractVersion !== undefined) return { type: 'run_frame', frame: o as unknown as MuxWsFrame };
      return terminalError(o as unknown as Partial<MuxErrorResponse>);
    default:
      // Any other run envelope (run_started, assistant_text, tool_call_proposed, ...); unknown chat events are ignored.
      return o.contractVersion !== undefined && typeof o.eventType === 'string' ? { type: 'run_frame', frame: o as unknown as MuxWsFrame } : null;
  }
}

/** The stream's terminal `error` event from its `ErrorResponse` body. */
function terminalError(body: Partial<MuxErrorResponse>): ChatStreamEvent {
  return {
    type: 'error',
    code: typeof body.code === 'string' && body.code ? body.code : 'InternalServerError',
    message: typeof body.message === 'string' && body.message ? body.message : 'The run failed.',
    requestId: typeof body.requestId === 'string' ? body.requestId : undefined,
  };
}

export interface ChatStreamOptions {
  client: ApiClient;
  machineId: string;
  request: MuxChatRequest;
  getAccessToken: () => Promise<string | null>;
  /** Called once after a 401 to rotate tokens; true means retry. */
  refresh: () => Promise<boolean>;
  onEvent: (event: ChatStreamEvent) => void;
  /** HTTP failure before streaming began, with the parsed error code and message. */
  onError: (status: number, code: string, message: string) => void;
  onDone: () => void;
  xhrFactory?: () => XhrLike;
}

/**
 * Start a chat turn on a machine through the relay and stream its events. One automatic retry after a 401 (rotated
 * access token). Returns a handle whose abort() stops reading; the relay then tells the machine to cancel.
 */
export function startChatStream(options: ChatStreamOptions): SseHandle {
  let current: SseHandle | null = null;
  let aborted = false;

  const attempt = async (retried: boolean) => {
    const token = await options.getAccessToken();
    if (aborted) return;
    current = streamSse({
      url: options.client.url(relayPath(options.machineId, '/v3.0/api/chat/stream')),
      method: 'POST',
      headers: {
        'Content-Type': 'application/json',
        ...(token ? { Authorization: 'Bearer ' + token } : {}),
      },
      body: JSON.stringify(options.request),
      xhrFactory: options.xhrFactory,
      onEvent: (event) => {
        const typed = toChatEvent(event);
        if (typed) options.onEvent(typed);
      },
      onError: (status, bodyText) => {
        if (status === 401 && !retried) {
          void options.refresh().then((ok) => {
            if (aborted) return;
            if (ok) void attempt(true);
            else options.onError(401, 'Unauthorized', 'Your session ended. Sign in again.');
          });
          return;
        }
        const { code, message } = parseError(status, bodyText);
        options.onError(status, code, message);
      },
      onDone: options.onDone,
    });
  };

  void attempt(false);
  return {
    abort() {
      aborted = true;
      current?.abort();
    },
  };
}

/**
 * Error code, message, and request id from an `ErrorResponse` body (`{ code, message, requestId, ... }`), which Mux Cloud
 * (a relay failure such as `MachineOffline`) and a 3.0 machine both send. A body without a `code` keeps the status code.
 */
export function parseError(status: number, bodyText: string): { code: string; message: string; requestId?: string } {
  if (status === 0) return { code: 'NetworkError', message: 'Could not reach Mux Cloud. Check your connection.' };
  try {
    const body = JSON.parse(bodyText) as Record<string, unknown>;
    const code = typeof body.code === 'string' && body.code ? body.code : 'HttpError' + status;
    const message = typeof body.message === 'string' ? body.message : 'HTTP ' + status;
    return typeof body.requestId === 'string' ? { code, message, requestId: body.requestId } : { code, message };
  } catch {
    return { code: 'HttpError' + status, message: 'HTTP ' + status };
  }
}
