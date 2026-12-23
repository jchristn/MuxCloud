import { MuxSocket, type MuxHttp, type WebSocketLike } from '@mux/sdk/rest';
import type { SocketLike } from '@dashboard/lib';
import type { MuxApprovalDecision, MuxErrorResponse, MuxWsFrame } from '@/types/mux';

export type MachineSocketState = 'connecting' | 'open' | 'closed';

export interface MachineSocketOptions {
  /** The machine's `@mux/sdk` transport (`MachineApi.http`): the relay prefix the socket path hangs off. */
  http: MuxHttp;
  /** URL for one connection attempt: `wss://host/m/{id}/v3.0/ws?ticket=...` (a fresh Mux Cloud ticket each time). */
  getUrl: () => Promise<string>;
  socketFactory: (url: string) => SocketLike;
  /** What to subscribe to once open: a session's runs, or every session change (`all`). */
  subscription: { sessionId?: string; runId?: string; all?: boolean };
  onFrame: (frame: MuxWsFrame) => void;
  /**
   * The socket's own `error` frame (an `ErrorResponse`: `Unauthorized` before a 1008 close, `BadRequest`, `NotFound` for
   * an unknown run). A run's `error` envelope carries `contractVersion` and goes to `onFrame` instead.
   */
  onError?: (error: MuxErrorResponse) => void;
  onStateChange?: (state: MachineSocketState) => void;
  setTimer?: (fn: () => void, ms: number) => unknown;
  clearTimer?: (handle: unknown) => void;
  /** Reconnect cap in milliseconds. Default 30000. */
  maxDelayMs?: number;
}

/**
 * A machine's own mux WebSocket (`/v3.0/ws`) through the relay, as an `@mux/sdk` `MuxSocket` (WEBSOCKETS_API.md
 * section 3). The relay authenticates the connection with a single-use Mux Cloud ticket in the URL and removes it before
 * the frames reach the machine, so the SDK opens the socket in its header mode with a factory that dials the ticketed
 * URL (the SDK's own ticket route would issue a machine ticket the relay does not accept). Subscribes once open,
 * reconnects with backoff (1 s doubling to 30 s) because the relayed socket closes whenever the machine's tunnel drops,
 * and sends approvals. Frames are mux's canonical run envelopes plus `approval_requested` / `approval_resolved`,
 * `ask_user` / `ask_user_resolved`, `transcript_changed`, and `sessions_changed`; `server_connected` needs no handling.
 */
export class MachineSocket {
  private readonly options: MachineSocketOptions;
  private socket: MuxSocket | null = null;
  private stopped = true;
  private attempt = 0;
  private timer: unknown = null;
  private state: MachineSocketState = 'closed';

  constructor(options: MachineSocketOptions) {
    this.options = options;
  }

  get connectionState(): MachineSocketState {
    return this.state;
  }

  start(): void {
    if (!this.stopped) return;
    this.stopped = false;
    void this.connect();
  }

  stop(): void {
    this.stopped = true;
    if (this.timer !== null) {
      (this.options.clearTimer ?? ((h) => clearTimeout(h as ReturnType<typeof setTimeout>)))(this.timer);
      this.timer = null;
    }
    const socket = this.socket;
    this.socket = null;
    if (socket) {
      try {
        socket.close(1000, 'client stopped');
      } catch {
        // Already closed.
      }
    }
    this.setState('closed');
  }

  /** Approve or deny a pending tool call (mux WS action `approve`). Returns false when the socket is not open. */
  approve(runId: string, toolCallId: string, decision: MuxApprovalDecision): boolean {
    if (!this.socket || this.state !== 'open') return false;
    try {
      // send(), not approve(): the SDK's approve() is typed for the 3.0 decisions only, and mux 3.1 also takes
      // always-tool and always-pattern[:<glob>].
      this.socket.send({ action: 'approve', runId, toolCallId, decision });
      return true;
    } catch {
      return false;
    }
  }

  /** Send a message into a running turn (mux 3.1 WS action `steer`). Returns false when the socket is not open. */
  steer(runId: string, text: string): boolean {
    if (!this.socket || this.state !== 'open') return false;
    try {
      this.socket.send({ action: 'steer', runId, text });
      return true;
    } catch {
      return false;
    }
  }

  private setState(state: MachineSocketState): void {
    if (this.state === state) return;
    this.state = state;
    this.options.onStateChange?.(state);
  }

  private async connect(): Promise<void> {
    if (this.stopped) return;
    this.setState('connecting');
    let socket: MuxSocket;
    try {
      const url = await this.options.getUrl();
      if (this.stopped) return;
      const sub = this.options.subscription;
      socket = await MuxSocket.connect(this.options.http, {
        auth: 'bearer',
        factory: () => this.options.socketFactory(url) as unknown as WebSocketLike,
        runId: sub.runId,
        sessionId: sub.sessionId,
        all: sub.all && !sub.sessionId && !sub.runId,
      });
      // A session subscription can also carry global session-list changes.
      if (sub.all && (sub.sessionId || sub.runId)) socket.subscribeAll();
    } catch {
      this.scheduleReconnect();
      return;
    }
    if (this.stopped) {
      socket.close(1000, 'client stopped');
      return;
    }
    this.socket = socket;
    this.attempt = 0;
    this.setState('open');
    socket.on('*', (event) => {
      const frame = event as unknown as MuxWsFrame;
      if (isSocketError(frame)) this.options.onError?.(frame as unknown as MuxErrorResponse);
      else this.options.onFrame(frame);
    });
    void socket.closed.then(() => {
      if (this.socket !== socket) return;
      this.socket = null;
      this.setState('closed');
      this.scheduleReconnect();
    });
  }

  private scheduleReconnect(): void {
    if (this.stopped) return;
    this.attempt++;
    const delay = Math.min(this.options.maxDelayMs ?? 30_000, 1000 * Math.pow(2, Math.min(this.attempt - 1, 10)));
    const setTimer = this.options.setTimer ?? ((fn, ms) => setTimeout(fn, ms));
    this.timer = setTimer(() => {
      this.timer = null;
      void this.connect();
    }, delay);
  }
}

/** True for the socket's own `error` frame (an `ErrorResponse`), as opposed to a run's `error` envelope. */
export function isSocketError(frame: MuxWsFrame): boolean {
  return frame.eventType === 'error' && frame.contractVersion === undefined;
}
