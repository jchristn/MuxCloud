import { useCallback, useEffect } from 'react';
import { mentionAtEnd } from '@/lib/chatCommands';
import { listAll, type MachineApi } from '@/relay/machineApi';
import { markSeen } from '@/storage/chatStore';
import type { MuxCheckpointStatus, MuxEndpoint, MuxRunTask } from '@/types/mux';
import type { ConversationState } from './useConversationState';

/**
 * What the composer and header know about the machine: its endpoints and the chosen one's model readiness, skill
 * names and `@path` completions for autocomplete, whether this caller may auto-approve tools, the folder's undo and
 * redo checkpoints, and the task plan and context use of the run in progress. Returns `refreshCheckpoint`.
 */
export function useMachineContext(api: MachineApi, machineId: string, online: boolean, s: ConversationState): () => void {
  const { endpoint, folder, sessionId, runId, input } = s;
  const { setEndpoints, setEndpoint, setSkillNames, setModelState, setCheckpoint, setTasks, setContextTokens, setFileSuggestions, setCanAutoApprove } = s;

  useEffect(() => {
    if (!online) return;
    void listAll((q) => api.endpoints.listEndpoints(q))
      .then((items) => {
        const list = items as unknown as MuxEndpoint[];
        setEndpoints(list);
        setEndpoint((current) => current || list.find((e) => e.isDefault)?.name || list[0]?.name || '');
      })
      .catch(() => undefined);
    // Skill names for autocomplete (an optional extra).
    void listAll((q) => api.skills.listSkills(q))
      .then((list) => setSkillNames(list.filter((x) => x.enabled && x.valid && x.name).map((x) => x.name)))
      .catch(() => undefined);
  }, [api, online, setEndpoints, setEndpoint, setSkillNames]);

  // Model readiness for the chosen endpoint (POST /endpoints/{id}/load), shown as a dot by the endpoint name.
  useEffect(() => {
    if (!online || !endpoint) return;
    let alive = true;
    void Promise.resolve().then(() => alive && setModelState({ state: 'loading' }));
    void api.endpoints
      .loadEndpointModel(endpoint)
      .then((r) => alive && setModelState(r.ok ? { state: 'ready' } : { state: 'unreachable', error: r.error }))
      .catch((e: unknown) => alive && setModelState({ state: 'unreachable', error: e instanceof Error ? e.message : String(e) }));
    return () => {
      alive = false;
    };
  }, [api, online, endpoint, setModelState]);

  // Undo / redo of a turn's file changes are available when the folder is a git repository.
  const refreshCheckpoint = useCallback(() => {
    if (!online || !folder) {
      setCheckpoint(null);
      return;
    }
    void api.checkpoints
      .getCheckpointStatus({ workingDirectory: folder })
      .then((c) => setCheckpoint(c as unknown as MuxCheckpointStatus))
      .catch(() => setCheckpoint(null));
  }, [api, online, folder, setCheckpoint]);
  useEffect(() => {
    void Promise.resolve().then(refreshCheckpoint);
  }, [refreshCheckpoint]);

  // This device has now seen the conversation (unread dots in the lists).
  useEffect(() => {
    if (sessionId) void markSeen(machineId, sessionId);
  }, [machineId, sessionId]);

  // The task plan of the run in progress, polled while it works.
  useEffect(() => {
    if (!runId || !online) return;
    let alive = true;
    const poll = () =>
      void api.runs
        .getRun(runId)
        .then((r) => {
          if (!alive) return;
          if (r.tasks && r.tasks.length > 0)
            setTasks({ tasks: r.tasks as unknown as MuxRunTask[], completed: r.completedTaskCount ?? 0, total: r.totalTaskCount ?? r.tasks.length });
          if (r.finalEstimatedTokens) setContextTokens(r.finalEstimatedTokens);
        })
        .catch(() => undefined);
    poll();
    const timer = setInterval(poll, 3000);
    return () => {
      alive = false;
      clearInterval(timer);
    };
  }, [api, runId, online, setTasks, setContextTokens]);

  // `@path` completion while a mention is being typed.
  const typedMention = mentionAtEnd(input);
  useEffect(() => {
    if (typedMention === null || !online) return;
    let alive = true;
    const timer = setTimeout(() => {
      void api.context
        .completeFileMentions({ prefix: typedMention, workingDirectory: folder || undefined, max: 12 })
        .then((r) => alive && setFileSuggestions((r.mentions ?? r.paths ?? []).map((m) => ({ label: m.replace(/^@/, ''), insert: m }))))
        .catch(() => alive && setFileSuggestions([]));
    }, 200);
    return () => {
      alive = false;
      clearTimeout(timer);
    };
  }, [api, typedMention, folder, online, setFileSuggestions]);

  useEffect(() => {
    if (!online) return;
    void api.chat
      .getChatCapabilities()
      .then((c) => setCanAutoApprove(!!c?.autoApproveTools))
      .catch(() => setCanAutoApprove(false));
  }, [api, online, setCanAutoApprove]);

  return refreshCheckpoint;
}
