import { useCallback } from 'react';
import { settingsService, type SettingsPayload } from '../services/settings/settingsService';
import { useFetch } from './useFetch';
import { useMutation } from './useMutation';

export function useSettings() {
  const { data, loading, error, reload, setData } = useFetch(() => settingsService.get(), []);
  return { settings: data, loading, error, reload, setSettings: setData };
}

export function useSaveSettings() {
  const action = useCallback((payload: SettingsPayload) => settingsService.update(payload), []);
  return useMutation(action);
}

// A allowlist de destinos das etapas HTTP (RN-H11).
export function useHttpHosts() {
  const { data, loading, error, reload, setData } = useFetch(
    () => settingsService.getHttpHosts(),
    [],
  );
  const save = useMutation(
    useCallback((hosts: string[]) => settingsService.updateHttpHosts(hosts), []),
  );

  // Grava a lista inteira e já mostra o que o servidor normalizou; em falha mantém a lista anterior.
  const replace = useCallback(
    async (hosts: string[]) => {
      const saved = await save.execute(hosts);
      if (saved) setData(saved);
      return saved;
    },
    [save, setData],
  );

  return {
    hosts: data?.hosts ?? [],
    loading,
    error,
    reload,
    replace,
    saving: save.loading,
    saveError: save.error,
    resetError: save.reset,
  };
}
