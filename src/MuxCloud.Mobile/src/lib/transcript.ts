import type { ChatStreamEvent } from '@/relay/chatStream';
import type { MuxAttachments, MuxChatMessage, MuxChatStats, MuxSessionDetail, MuxWsFrame } from '@/types/mux';

/** A tool call shown inside an assistant turn. */
export interface ToolLine {
  id: string;
  name: string;
  status: 'running' | 'ok' | 'fail' | string;
  elapsedMs?: number;
  /** JSON arguments, when known. */
  arguments?: string;
  /** The tool's full output, when known. */
  result?: string;
}

/** One rendered turn. `pending` marks the assistant turn still streaming. */
export interface Turn {
  key: string;
  role: 'user' | 'assistant' | 'system' | 'tool';
  content: string;
  thinking?: string;
  tools: ToolLine[];
  model?: string;
  stats?: MuxChatStats;
  pending?: boolean;
  error?: boolean;
  displayOnly?: boolean;
  /** Run that produced this turn, for the turn info sheet (`GET /runs/{id}`). */
  runId?: string;
  /** Local-only rich content rendered instead of `content` (the clickable help card). */
  card?: 'help';
  /** On a user turn: what its `@path` mentions attached (the `attachments_resolved` chat event). */
  attachments?: MuxAttachments;
  /** The text mux saved, when it differs from what is shown (a prompt with its mentioned files appended). */
  sentContent?: string;
  /**
   * On a user turn mux added inside a run (mux 3.1): `verify`, `stop_hook`, or `steering`. Such a turn belongs to the
   * turn before it; only a user turn without an origin starts a turn (what Retry reruns).
   */
  origin?: string;
}

/** A pending tool approval, from an `approval_requested` frame (the chat stream event and the socket frame are the same). */
export interface PendingApproval {
  runId: string;
  toolCallId: string;
  toolName: string;
  arguments: string;
  autoApproveSeconds: number;
  receivedAt: number;
  sessionId?: string;
  /** mux 3.1: the allow-rule pattern "Always allow <pattern>" saves, when there is one. */
  suggestedPattern?: string;
  /** mux 3.1: the approval rule that asked, as mux names it. */
  matchedRule?: string;
  /**
   * True when the machine's mux takes rule-saving answers (`always-tool`, `always-pattern`). mux 3.1 always writes the
   * `suggestedPattern` and `matchedRule` keys (null when empty); an older mux writes neither and treats those answers
   * as a denial, so the card must not offer them.
   */
  rulesSupported?: boolean;
}

/**
 * Turn a stored transcript into display turns, the way the local mux dashboard does: tool-role messages fold into the
 * preceding assistant turn as tool lines, and assistant tool calls are listed by name.
 */
export function turnsFromDetail(detail: MuxSessionDetail | null): Turn[] {
  if (!detail) return [];
  const turns: Turn[] = [];
  detail.messages.forEach((m: MuxChatMessage, index) => {
    const role = (m.role || 'assistant').toLowerCase();
    if (role === 'tool') {
      const last = turns[turns.length - 1];
      if (last && last.role === 'assistant') {
        const line = last.tools.find((t) => t.id === m.toolCallId);
        if (line) {
          line.status = 'ok';
          line.result = m.content ?? '';
        }
      }
      return;
    }
    // mux saves a user prompt with its @mentioned files appended; show the prompt and an attachments line instead,
    // and keep the full text so the next turn's history still carries the files.
    const mention = role === 'user' ? splitMentionBlock(m.content ?? '') : null;
    turns.push({
      key: 'm' + index,
      role: role === 'user' || role === 'system' ? role : 'assistant',
      content: mention ? mention.text : (m.content ?? ''),
      sentContent: mention ? m.content : undefined,
      attachments: mention?.attachments,
      thinking: m.reasoning ?? undefined,
      tools: (m.toolCalls ?? []).map((c) => ({ id: c.id, name: c.name, status: 'ok', arguments: c.arguments })),
      model: m.model ?? undefined,
      stats: m.stats ?? undefined,
      displayOnly: m.displayOnly,
      origin: role === 'user' ? m.origin || (m.steering ? 'steering' : undefined) : undefined,
    });
  });
  return turns;
}

/**
 * The key of the user turn Retry reruns: the last user turn the person typed (no origin), or null when there is none.
 */
export function retryTurnKey(turns: Turn[]): string | null {
  for (let i = turns.length - 1; i >= 0; i--) {
    const x = turns[i];
    if (x.role === 'user' && !x.origin && !x.pending && !x.card) return x.key;
  }
  return null;
}

/**
 * Apply one chat-stream event to the streaming assistant turn (mutates and returns it). Run envelopes go through
 * {@link applyRunFrame}, except a run's non-terminal `error` envelope: the run goes on, and when it produced no reply the
 * stream ends with its own `error` event, as the machine's dashboard shows it.
 */
export function applyChatEvent(turn: Turn, event: ChatStreamEvent): Turn {
  switch (event.type) {
    case 'run_frame':
      if (event.frame.eventType !== 'error') applyRunFrame(turn, event.frame);
      break;
    case 'turn_completed':
      turn.content = event.reply.content || turn.content;
      turn.model = event.reply.model || turn.model;
      turn.stats = event.reply.stats ?? turn.stats;
      turn.pending = false;
      break;
    case 'error':
      turn.content = turn.content ? turn.content + '\n\n' + event.message : event.message;
      turn.error = true;
      turn.pending = false;
      break;
    case 'run_canceled':
      turn.pending = false;
      break;
    default:
      break;
  }
  return turn;
}

/** Display text of a tool's arguments or result: mux sends parsed JSON objects, or the raw text when it is not JSON. */
export function toolText(value: unknown, indent?: number): string | undefined {
  if (value === undefined || value === null) return undefined;
  if (typeof value === 'string') return value;
  return JSON.stringify(value, null, indent);
}

/** Apply one run envelope (a mirrored run, or the chat stream's own run) to a live turn. Returns true when the run finished. */
export function applyRunFrame(turn: Turn, frame: MuxWsFrame): boolean {
  switch (frame.eventType) {
    case 'assistant_text':
      turn.content += frame.text ?? '';
      return false;
    case 'assistant_thinking':
      turn.thinking = (turn.thinking ?? '') + (frame.text ?? '');
      return false;
    case 'tool_call_proposed': {
      // Replayed runs (after a reconnect) send the same proposal again: keep one line per tool call.
      const id = frame.toolCall?.id ?? '';
      const args = toolText(frame.toolCall?.arguments);
      const existing = id ? turn.tools.find((t) => t.id === id) : undefined;
      if (existing) existing.status = 'running';
      else turn.tools.push({ id, name: frame.toolCall?.name ?? '', status: 'running', ...(args !== undefined ? { arguments: args } : {}) });
      return false;
    }
    case 'tool_call_completed': {
      const ok = frame.result?.success !== false;
      const result = toolText(frame.result?.content, 2);
      const line = turn.tools.find((t) => t.id === frame.toolCallId);
      if (line) {
        line.status = ok ? 'ok' : 'fail';
        line.elapsedMs = frame.elapsedMs;
        if (result !== undefined) line.result = result;
      } else {
        turn.tools.push({
          id: frame.toolCallId ?? '',
          name: frame.toolName ?? '',
          status: ok ? 'ok' : 'fail',
          elapsedMs: frame.elapsedMs,
          ...(result !== undefined ? { result } : {}),
        });
      }
      return false;
    }
    case 'error':
      turn.content += (turn.content ? '\n\n' : '') + (frame.message ?? 'error');
      turn.error = true;
      return false;
    case 'run_completed':
      turn.pending = false;
      // A canceled or failed run leaves its unfinished tool calls behind; they will not complete now.
      for (const t of turn.tools) if (t.status === 'running') t.status = 'canceled';
      return true;
    default:
      return false;
  }
}

/** Approval from an `approval_requested` frame (socket or chat stream), or null for any other frame. */
export function approvalFromFrame(frame: MuxWsFrame, now: number): PendingApproval | null {
  if (frame.eventType !== 'approval_requested' || !frame.runId || !frame.toolCallId) return null;
  return {
    runId: frame.runId,
    toolCallId: frame.toolCallId,
    toolName: frame.toolName ?? '',
    arguments: frame.arguments ?? '',
    autoApproveSeconds: Math.max(0, frame.toolAutoApproveSeconds ?? 0),
    receivedAt: now,
    sessionId: frame.sessionId,
    suggestedPattern: frame.suggestedPattern || undefined,
    matchedRule: frame.matchedRule || undefined,
    rulesSupported: 'suggestedPattern' in frame || 'matchedRule' in frame,
  };
}

/** Seconds left before an approval auto-approves, or null when it never does. */
export function secondsRemaining(approval: PendingApproval, now: number): number | null {
  if (approval.autoApproveSeconds <= 0) return null;
  return Math.max(0, Math.ceil(approval.autoApproveSeconds - (now - approval.receivedAt) / 1000));
}

/** Messages to send with the next turn, the way the local dashboard builds them (no pending or local-only turns). */
export function historyForRequest(turns: Turn[]): { role: string; content: string; displayOnly?: boolean; origin?: string }[] {
  return turns
    .filter((t) => !t.pending && !t.error && (t.role === 'user' || t.role === 'assistant' || (t.role === 'system' && t.displayOnly)))
    .map((t) =>
      t.displayOnly
        ? { role: t.role, content: t.content, displayOnly: true }
        : t.origin
          ? { role: t.role, content: t.sentContent ?? t.content, origin: t.origin }
          : { role: t.role, content: t.sentContent ?? t.content },
    );
}

/**
 * Splits mux's `<mentioned-files>` block (FileMentionResolver.BuildBlock) off a saved user prompt. Returns null when
 * the prompt has none; otherwise the prompt text and the attached paths with their line or entry counts.
 */
export function splitMentionBlock(content: string): { text: string; attachments: MuxAttachments } | null {
  const start = content.lastIndexOf('<mentioned-files>');
  if (start < 0 || !content.trimEnd().endsWith('</mentioned-files>')) return null;
  const block = content.slice(start);
  const attached: MuxAttachments['attached'] = [];
  for (const m of block.matchAll(/<(file|directory) path="([^"]*)" (?:lines|entries)="(\d+)"/g)) {
    attached.push({ path: m[2], kind: m[1], lines: m[1] === 'file' ? Number(m[3]) : undefined });
  }
  return { text: content.slice(0, start).trimEnd(), attachments: { attached, skipped: [], notes: [], totalBytes: 0 } };
}

/** Parse a chat slash command. Built-in commands win over skills with the same name. */
export function parseSlash(text: string): { command: string; args: string } | null {
  const trimmed = text.trim();
  if (!trimmed.startsWith('/')) return null;
  const space = trimmed.indexOf(' ');
  return space < 0 ? { command: trimmed.slice(1).toLowerCase(), args: '' } : { command: trimmed.slice(1, space).toLowerCase(), args: trimmed.slice(space + 1).trim() };
}

/** Chat commands that open a management screen, mapped to the mobile route segment (mirrors the dashboard CHAT_HELP). */
export const SLASH_SCREENS: Record<string, string> = {
  usage: 'usage',
  endpoints: 'endpoints',
  models: 'endpoints',
  mcp: 'mcp',
  prompts: 'prompts',
  skills: 'skills',
  subagents: 'subagents',
  pricing: 'pricing',
  routing: 'routing',
  plugins: 'hooks',
  hooks: 'hooks',
  commands: 'commands',
  keybindings: 'keybindings',
  settings: 'settings',
  processes: 'processes',
  search: 'search',
};
