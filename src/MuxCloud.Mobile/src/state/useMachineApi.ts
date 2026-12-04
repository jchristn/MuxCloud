import { useMemo } from 'react';
import { MachineApi } from '@/relay/machineApi';
import { useAuth } from './AuthContext';

/** The relayed mux API (`@mux/sdk`) for one machine. */
export function useMachineApi(machineId: string): MachineApi {
  const { auth } = useAuth();
  return useMemo(() => new MachineApi(auth.client, machineId), [auth, machineId]);
}
