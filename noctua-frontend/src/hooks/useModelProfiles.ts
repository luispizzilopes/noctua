import { useCallback } from 'react';
import {
  modelProfileService,
  type ModelProfilePayload,
} from '../services/modelProfile/modelProfileService';
import { dashboardService } from '../services/dashboard/dashboardService';
import { useFetch } from './useFetch';
import { useMutation } from './useMutation';

export function useModelProfiles() {
  const { data, loading, error, reload } = useFetch(() => modelProfileService.getAll(), []);
  return { profiles: data?.items ?? [], loading, error, reload };
}

export function useAvailableModels() {
  const { data } = useFetch(() => modelProfileService.getSuggestedModels(), []);
  return data ?? [];
}

export function useModelUsage(days: number) {
  const { data, loading, error } = useFetch(() => dashboardService.getUsage(days), [days]);
  return { usage: data, loading, error };
}

export function useModelProfileMutations() {
  const create = useMutation(
    useCallback((payload: ModelProfilePayload) => modelProfileService.create(payload), []),
  );
  const update = useMutation(
    useCallback(
      (id: string, payload: ModelProfilePayload) => modelProfileService.update(id, payload),
      [],
    ),
  );
  const setDefault = useMutation(
    useCallback((id: string) => modelProfileService.setDefault(id), []),
  );
  const remove = useMutation(useCallback((id: string) => modelProfileService.remove(id), []));
  return { create, update, setDefault, remove };
}
