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
