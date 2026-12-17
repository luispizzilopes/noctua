import { useCallback } from 'react';
import {
  secretService,
  type CreateSecretPayload,
  type UpdateSecretPayload,
} from '../services/secret/secretService';
import { useFetch } from './useFetch';
import { useMutation } from './useMutation';

export function useSecrets() {
  const { data, loading, error, reload } = useFetch(() => secretService.getAll(), []);
  return { secrets: data?.items ?? [], loading, error, reload };
}

export function useSecretMutations() {
  const create = useMutation(
    useCallback((payload: CreateSecretPayload) => secretService.create(payload), []),
  );
  const update = useMutation(
    useCallback(
      (name: string, payload: UpdateSecretPayload) => secretService.update(name, payload),
      [],
    ),
  );
  const remove = useMutation(useCallback((name: string) => secretService.remove(name), []));
  return { create, update, remove };
}
