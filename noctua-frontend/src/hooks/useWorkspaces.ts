import { useCallback } from 'react';
import { workspaceService, type WorkspacePayload } from '../services/workspace/workspaceService';
import { useFetch } from './useFetch';
import { useMutation } from './useMutation';

export function useWorkspaces() {
  const { data, loading, error, reload } = useFetch(() => workspaceService.getAll(), []);
  return { workspaces: data?.items ?? [], loading, error, reload };
}

export function useWorkspaceMutations() {
  const create = useMutation(
    useCallback((payload: WorkspacePayload) => workspaceService.create(payload), []),
  );
  const update = useMutation(
    useCallback(
      (id: string, payload: WorkspacePayload) => workspaceService.update(id, payload),
      [],
    ),
  );
  const remove = useMutation(useCallback((id: string) => workspaceService.remove(id), []));
  return { create, update, remove };
}

export function useWorkspacePicker() {
  const pick = useMutation(useCallback(() => workspaceService.pickFolder(), []));
  const inspect = useMutation(useCallback((path: string) => workspaceService.inspect(path), []));
  return { pick, inspect };
}
