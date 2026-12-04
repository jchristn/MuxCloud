/**
 * The "update required" state (P3.12, ENDPOINT_SYNC_PLAN.md P4.4): Mux Cloud answers a client below its configured
 * minimum with `426 ClientUpgradeRequired`. The first such answer to any request (a cloud call or a relayed machine
 * call, both of which go through the ApiClient's fetch) puts the app into this state, which lasts until the app
 * restarts. Host agnostic, so it is unit tested in Node.
 */
export interface UpgradeState {
  /** True once any request was answered 426. */
  required: boolean;
  /** The server's message from that answer, or null when it sent none. */
  message: string | null;
}

type Listener = (state: UpgradeState) => void;

/** A small observable holding the update-required state. */
export class UpgradeStore {
  private state: UpgradeState = { required: false, message: null };
  private listeners = new Set<Listener>();

  getState(): UpgradeState {
    return this.state;
  }

  subscribe(listener: Listener): () => void {
    this.listeners.add(listener);
    return () => {
      this.listeners.delete(listener);
    };
  }

  /** Enter the update-required state. Later reports keep the first message. */
  report(message: string | null): void {
    if (this.state.required) return;
    this.state = { required: true, message: message && message.trim() ? message.trim() : null };
    for (const listener of this.listeners) listener(this.state);
  }
}

/** The app-wide store, read by the root layout. */
export const upgradeStore = new UpgradeStore();

/** The `message` of a 426 body (`{ code, message }`, or the 2.x `{ error, message }`), or null. */
async function messageOf(response: Response): Promise<string | null> {
  try {
    const body = (await response.clone().json()) as { message?: unknown } | null;
    return typeof body?.message === 'string' ? body.message : null;
  } catch {
    return null;
  }
}

/**
 * Wrap a fetch so a `426` answer calls `onUpgradeRequired` with the server's message. The answer itself still reaches
 * the caller unchanged, so the screen that made the request shows its error as usual.
 */
export function watchForUpgrade(onUpgradeRequired: (message: string | null) => void, fetchImpl?: typeof fetch): typeof fetch {
  return (async (input: RequestInfo | URL, init?: RequestInit) => {
    const response = await (fetchImpl ?? fetch)(input, init);
    if (response.status === 426) onUpgradeRequired(await messageOf(response));
    return response;
  }) as typeof fetch;
}
