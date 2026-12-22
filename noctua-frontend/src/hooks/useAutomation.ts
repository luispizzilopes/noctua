import { useCallback, useState } from 'react';
import { automationService } from '../services/automation/automationService';
import type { AutomationDocument } from '../types/automation';
import { extractFieldErrors } from '../utils/apiError';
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

// `fieldErrors`: o que a API recusou, por caminho do campo (ex.: "steps[1].http.url"), para ligar a mensagem ao campo na tela.
export function useSaveAutomation() {
  const [fieldErrors, setFieldErrors] = useState<Record<string, string>>({});
  const mutation = useMutation(
    useCallback(async (id: string | undefined, document: AutomationDocument) => {
      setFieldErrors({});
      try {
        return await (id
          ? automationService.update(id, document)
          : automationService.create(document));
      } catch (err) {
        setFieldErrors(extractFieldErrors(err));
        throw err;
      }
    }, []),
  );
  return { ...mutation, fieldErrors };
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
