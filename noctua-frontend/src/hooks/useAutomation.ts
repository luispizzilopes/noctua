import { useCallback } from 'react';
import { automationService } from '../services/automation/automationService';
import type { AutomationDocument } from '../types/automation';
import { useFetch } from './useFetch';
import { useMutation } from './useMutation';

// `id` ausente = automação nova (nada a carregar).
export function useAutomation(id: string | undefined) {
  const { data, loading, error, reload, setData } = useFetch(
    () => (id ? automationService.getById(id) : Promise.resolve(null)),
    [id],
  );
  return { automation: data, loading: id ? loading : false, error, reload, setAutomation: setData };
}

export function useSaveAutomation() {
  return useMutation(
    useCallback(
      (id: string | undefined, document: AutomationDocument) =>
        id ? automationService.update(id, document) : automationService.create(document),
      [],
    ),
  );
}

export function useResolvePendency() {
  return useMutation(
    useCallback(
      (id: string, pendencyId: string, workspaceId: string | null) =>
        automationService.resolvePendency(id, pendencyId, workspaceId),
      [],
    ),
  );
}

export function useNextOccurrences(id: string | undefined, version: number | undefined) {
  const { data, loading, error } = useFetch(
    () => (id ? automationService.getNextOccurrences(id) : Promise.resolve(null)),
    [id, version],
  );
  return { occurrences: data?.occurrences ?? [], loading, error };
}
