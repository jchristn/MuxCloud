import { Alert } from 'react-native';
import type { SessionSaveRequest } from '@mux/sdk/rest';
import type { TFunction } from 'i18next';
import { ApiError, relayError } from '@dashboard/api';
import { canonicalCommand, EFFORT_LEVELS, memoryNameFromText, parseLabels, parseMemoryCommand, parseQuickMemory, parseTags, TRUST_LEVELS } from '@/lib/chatCommands';
import { isMissingRoute } from '@/lib/routeSupport';
import { parseSlash, SLASH_SCREENS } from '@/lib/transcript';
import { listAll, type MachineApi } from '@/relay/machineApi';
import { rememberPrompt } from '@/storage/chatStore';
import type { MuxEndpoint } from '@/types/mux';
import { answerTurn } from './turns';
import type { ChatTurn } from './useChatTurn';
import type { ConversationState } from './useConversationState';

/** What {@link useSlashCommands} returns. */
export interface SlashCommands {
  /** Run a chat command (`/undo`, `/memory`, `/compact`, ...); an unknown one is tried as a skill. */
  runCommand: (command: string, args: string, text: string) => Promise<void>;
  /** Send the composer's text: a `#` memory, a slash command, or a prompt. */
  send: () => Promise<void>;
  /** Switch the conversation to another endpoint, noting it in the transcript and saving it on the conversation. */
  switchEndpoint: (next: MuxEndpoint) => Promise<void>;
}

export interface SlashCommandContext {
  api: MachineApi;
  machineId: string;
  turn: ChatTurn;
  /** `/retry` (mux 3.1). */
  retry: (prompt?: string) => Promise<void>;
  loadDetail: () => Promise<void>;
  onOpenScreen?: (segment: string) => void;
  onNewConversation?: () => void;
  t: TFunction;
}

/** The chat commands, as on the desktop dashboard's chat. */
export function useSlashCommands(s: ConversationState, ctx: SlashCommandContext): SlashCommands {
  const { api, machineId, turn, retry, loadDetail, onOpenScreen, onNewConversation, t } = ctx;
  const { note, answer, runTurn } = turn;
  const { sessionId, detail, folder, endpoint, endpoints, busy, setError } = s;

  /** The memories in this conversation's folder and the global ones. */
  const memories = () => listAll((q) => api.memory.listMemories({ ...q, workingDirectory: folder || undefined }));
  const deleteMemory = (name: string, scope: string) => api.memory.deleteMemory(name, { scope, workingDirectory: folder || undefined });

  const runMemory = async (args: string) => {
    const m = parseMemoryCommand(args);
    const list = await memories();
    if (m.action === 'list') {
      answer(
        list.length === 0
          ? t('mobile.memory.none')
          : '**' + t('mobile.memory.title') + '**\n\n' + list.map((x) => '- `' + x.name + '` (' + x.scope + '): ' + x.description).join('\n'),
      );
      return;
    }
    if (m.action === 'show') {
      const found = list.find((x) => x.name === m.name);
      answer(found ? '**' + found.name + '** (' + found.scope + ')\n\n' + found.content : t('mobile.memory.notFound', { name: m.name }));
      return;
    }
    if (m.action === 'delete') {
      const found = list.find((x) => x.name === m.name);
      if (!found) return note(t('mobile.memory.notFound', { name: m.name }));
      await deleteMemory(found.name, found.scope);
      note(t('mobile.memory.deleted', { name: found.name }));
      return;
    }
    const doomed = list.filter((x) => x.scope === m.scope);
    if (doomed.length === 0) return note(t('mobile.memory.none'));
    Alert.alert(t('mobile.memory.clearTitle', { count: doomed.length }), t('mobile.memory.clearBody'), [
      { text: t('common.cancel'), style: 'cancel' },
      {
        text: t('common.delete'),
        style: 'destructive',
        onPress: async () => {
          for (const x of doomed) await deleteMemory(x.name, x.scope).catch(() => undefined);
          note(t('mobile.memory.cleared', { count: doomed.length }));
        },
      },
    ]);
  };

  const runCompact = async () => {
    if (!sessionId) return note(t('mobile.chat.saveFirst'));
    if (busy) return note(t('mobile.compact.busy'));
    note(t('mobile.compact.running'));
    try {
      const r = await api.sessions.compactSession(sessionId, { endpoint: endpoint || null });
      // Reload first (the transcript changed), then add the result, which a reload would otherwise clear.
      if (r.compacted) await loadDetail();
      note(
        r.compacted
          ? t('mobile.compact.done', {
              before: r.messagesBefore,
              after: r.messagesAfter,
              tokensBefore: r.estimatedTokensBefore,
              tokensAfter: r.estimatedTokensAfter,
            })
          : r.message || t('mobile.compact.nothing'),
      );
    } catch (e) {
      const failure = relayError(e);
      if (failure instanceof ApiError && failure.status === 409) note(t('mobile.compact.busy'));
      else if (isMissingRoute(e)) note(t('mobile.common.unsupported'));
      else setError(e);
    }
  };

  const runCommand = async (command: string, args: string, text: string) => {
    switch (command) {
      case 'new':
        return onNewConversation?.();
      case 'help':
        s.setTurns((list) => [...list, { ...answerTurn(''), card: 'help' }]);
        return;
      case 'stats':
      case 'context':
        return s.setStatsOpen(true);
      case 'mirror':
        return note(t('mobile.chat.mirrorAlways'));
      case 'history':
        return s.setHistoryOpen(true);
      case 'instructions':
        return s.setInstructionsOpen(true);
      case 'cwd':
        if (!args) return note(t('mobile.chat.cwdShow', { folder: folder || t('mobile.chat.defaultFolder') }));
        s.setCwdOverride(args);
        return note(t('mobile.chat.cwdSet', { folder: args }));
      case 'undo':
      case 'redo': {
        if (!folder) return note(t('mobile.chat.noFolder'));
        try {
          const r = command === 'undo' ? await api.checkpoints.undoCheckpoint({ workingDirectory: folder }) : await api.checkpoints.redoCheckpoint({ workingDirectory: folder });
          note(
            r.restored
              ? t(command === 'undo' ? 'mobile.chat.undone' : 'mobile.chat.redone', { label: r.label || '' })
              : t(command === 'undo' ? 'mobile.chat.nothingToUndo' : 'mobile.chat.nothingToRedo'),
          );
          s.setCheckpoint((c) => (c ? { ...c, canUndo: r.canUndo, canRedo: r.canRedo } : c));
        } catch (e) {
          setError(e);
        }
        return;
      }
      case 'retry':
        return retry(args || undefined);
      case 'memory':
        try {
          await runMemory(args);
        } catch (e) {
          setError(e);
        }
        return;
      case 'label':
      case 'tag': {
        if (!sessionId || !detail) return note(t('mobile.chat.saveFirst'));
        if (!args)
          return note(
            command === 'label'
              ? t('mobile.chat.labelsNow', { list: detail.labels.join(', ') || t('common.none') })
              : t('mobile.chat.tagsNow', { list: detail.tags.map((x) => x.key + '=' + x.value).join(', ') || t('common.none') }),
          );
        try {
          await api.sessions.updateSessionMetadata(sessionId, command === 'label' ? { addLabels: parseLabels(args) } : { setTags: parseTags(args) });
          note(t(command === 'label' ? 'mobile.chat.labelsAdded' : 'mobile.chat.tagsSet', { list: args }));
          await loadDetail();
        } catch (e) {
          setError(e);
        }
        return;
      }
      case 'effort': {
        const level = args.toLowerCase();
        if (!level) return s.setEffortOpen(true);
        if (!(EFFORT_LEVELS as readonly string[]).includes(level)) return note(t('mobile.chat.badEffort', { list: EFFORT_LEVELS.join(', ') }));
        try {
          const target = endpoints.find((e) => e.name === endpoint);
          const saved = (await api.endpoints.patchEndpoint(target?.id || endpoint, { reasoningEffort: level === 'off' ? null : level })) as unknown as MuxEndpoint;
          s.setEndpoints((list) => list.map((e) => (e.name === endpoint ? saved : e)));
          note(t('mobile.chat.effortSet', { endpoint, level: t('mobile.effort.' + level) }));
        } catch (e) {
          setError(e);
        }
        return;
      }
      case 'endpoint': {
        if (!args) return s.setPickEndpoint(true);
        const match = endpoints.find((e) => e.name.toLowerCase() === args.toLowerCase());
        if (match) void switchEndpoint(match);
        else note(t('mobile.chat.unknownEndpoint', { name: args }));
        return;
      }
      case 'worktrees':
        return onOpenScreen?.('worktrees');
      case 'compact':
        return runCompact();
      case 'trust': {
        const level = args.trim().toLowerCase();
        if (!level) return s.setTrustOpen(true);
        if (!(TRUST_LEVELS as readonly string[]).includes(level)) return note(t('mobile.trust.bad', { list: TRUST_LEVELS.join(', ') }));
        if (!folder) return note(t('mobile.chat.noFolder'));
        try {
          const r = await api.skills.setTrust({ workingDirectory: folder, level });
          note(t('mobile.trust.set', { folder: r.projectRoot || r.workingDirectory, level: t('mobile.trust.' + r.level) }));
        } catch (e) {
          if (isMissingRoute(e)) note(t('mobile.common.unsupported'));
          else setError(e);
        }
        return;
      }
      default:
        break;
    }
    if (SLASH_SCREENS[command]) return onOpenScreen?.(SLASH_SCREENS[command]);
    try {
      const expanded = await api.skills.expandSkill({ input: text, workingDirectory: folder });
      if (expanded.matched && expanded.prompt) {
        runTurn(expanded.prompt, { planMode: s.planMode });
        return;
      }
    } catch {
      // Fall through to the unknown-command notice.
    }
    note(t('mobile.chat.unknownCommand', { command: text }));
  };

  const send = async () => {
    const text = s.input.trim();
    if (!text || busy) return;
    void rememberPrompt(machineId, text);
    // "# text" (or "#global text") saves a memory without a model call, as on the desktop.
    const memo = parseQuickMemory(text);
    if (memo) {
      s.setInput('');
      try {
        const name = memoryNameFromText(memo.text);
        await api.memory.createMemory({ name, description: memo.text, content: memo.text, scope: memo.scope, workingDirectory: folder });
        note(t(memo.scope === 'global' ? 'mobile.memory.savedGlobal' : 'mobile.memory.saved', { name }));
      } catch (e) {
        setError(e);
      }
      return;
    }
    const slash = parseSlash(text);
    if (slash) {
      s.setInput('');
      await runCommand(canonicalCommand(slash.command), slash.args, text);
      return;
    }
    if (!endpoint) {
      setError(new Error(t('mobile.chat.noEndpoint')));
      return;
    }
    s.setInput('');
    runTurn(text, { planMode: s.planMode });
  };

  const switchEndpoint = async (next: MuxEndpoint) => {
    s.setPickEndpoint(false);
    if (next.name === endpoint) return;
    s.setEndpoint(next.name);
    if (!sessionId || !detail) return;
    // Same as the dashboard: note the switch in the transcript and persist the new endpoint on the conversation.
    const text = t('mobile.chat.switched', { endpoint: next.name, model: next.model });
    note(text);
    try {
      await api.sessions.replaceSession(sessionId, {
        id: sessionId,
        title: detail.title,
        endpointName: next.name,
        model: next.model,
        labels: detail.labels,
        tags: detail.tags,
        // The transcript goes back as the machine sent it, plus the note.
        messages: [...detail.messages, { role: 'system', content: text, displayOnly: true }] as unknown as SessionSaveRequest['messages'],
      });
    } catch (e) {
      setError(e);
    }
  };

  return { runCommand, send, switchEndpoint };
}
