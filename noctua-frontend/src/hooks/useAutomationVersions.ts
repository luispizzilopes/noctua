import { useCallback } from 'react';
import { automationService } from '../services/automation/automationService';
import { useFetch } from './useFetch';
import { useMutation } from './useMutation';

export function useAutomationVersions(id: string | undefined, currentVersion: number | undefined) {
  const { data, loading, error, reload } = useFetch(
    () => (id ? automationService.getVersions(id) : Promise.resolve([])),
    [id, currentVersion],
  );
  return { versions: data ?? [], loading, error, reload };
}

export function useVersionDiff() {
  return useMutation(
    useCallback(
      (id: string, from: number, to: number) => automationService.diffVersions(id, from, to),
      [],
    ),
  );
}

export function useRestoreVersion() {
  return useMutation(
    useCallback((id: string, number: number) => automationService.restoreVersion(id, number), []),
  );
}
