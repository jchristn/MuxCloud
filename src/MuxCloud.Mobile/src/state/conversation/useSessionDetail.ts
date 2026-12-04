import { useCallback, useEffect } from 'react';
import { ApiError, relayError } from '@dashboard/api';
import { turnsFromDetail } from '@/lib/transcript';
import type { MachineApi } from '@/relay/machineApi';
import type { MuxSessionDetail } from '@/types/mux';
import type { ConversationRefs, ConversationState } from './useConversationState';

/** The saved conversation (`GET /v3.0/api/sessions/{id}`), loaded on open and whenever `sessionId` changes. */
export function useSessionDetail(api: MachineApi, s: ConversationState, refs: ConversationRefs): () => Promise<void> {
  const { streamRef } = refs;
  const { sessionId, setLoading, setDetail, setTurns, setEndpoint, setError } = s;
  const loadDetail = useCallback(async () => {
    // A new conversation gets its id from the run event, but mux saves it only when the turn ends: loading it while
    // this screen is still streaming that turn would 404. The transcript is already on screen.
    if (!sessionId || streamRef.current) {
      setLoading(false);
      return;
    }
    try {
      const d = (await api.sessions.getSession(sessionId)) as unknown as MuxSessionDetail;
      setDetail(d);
      setTurns(turnsFromDetail(d));
      setEndpoint((current) => current || d.endpointName);
      setError(null);
    } catch (e) {
      // A conversation whose first turn is still running is not saved yet (mux writes it when the turn ends). The
      // live turn arrives over the machine socket, so a 404 here is not an error.
      const failure = relayError(e);
      if (failure instanceof ApiError && failure.status === 404) setError(null);
      else setError(e);
    } finally {
      setLoading(false);
    }
  }, [api, sessionId, streamRef, setLoading, setDetail, setTurns, setEndpoint, setError]);

  useEffect(() => {
    void Promise.resolve().then(loadDetail);
  }, [loadDetail]);

  return loadDetail;
}
