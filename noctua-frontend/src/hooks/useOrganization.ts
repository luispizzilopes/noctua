import { useCallback } from 'react';
import {
  organizationService,
  type BulkAction,
  type BulkSelector,
  type UpdateTagPayload,
} from '../services/organization/organizationService';
import { useFetch } from './useFetch';
import { useMutation } from './useMutation';

// Árvore de pastas com a contagem de automações.
export function useFolders() {
  const { data, loading, error, reload } = useFetch(() => organizationService.getFolders(), []);
  return {
    folders: data?.folders ?? [],
    unfiledCount: data?.unfiledCount ?? 0,
    totalCount: data?.totalCount ?? 0,
    loading,
    error,
    reload,
  };
}

export function useFolderActions() {
  const create = useMutation(
    useCallback(
      (name: string, parentId: string | null) => organizationService.createFolder(name, parentId),
      [],
    ),
  );
  const rename = useMutation(
    useCallback((id: string, name: string) => organizationService.renameFolder(id, name), []),
  );
  const move = useMutation(
    useCallback(
      (id: string, parentId: string | null) => organizationService.moveFolder(id, parentId),
      [],
    ),
  );
  const remove = useMutation(useCallback((id: string) => organizationService.deleteFolder(id), []));
  return { create, rename, move, remove };
}

// Etiquetas cadastradas (com cor e contagem): autocomplete e gestão.
export function useTags() {
  const { data, loading, error, reload } = useFetch(() => organizationService.getTags(), []);
  return { tags: data ?? [], loading, error, reload };
}

export function useTagActions() {
  const update = useMutation(
    useCallback(
      (id: string, payload: UpdateTagPayload) => organizationService.updateTag(id, payload),
      [],
    ),
  );
  const merge = useMutation(
    useCallback(
      (sourceId: string, targetId: string) => organizationService.mergeTag(sourceId, targetId),
      [],
    ),
  );
  return { update, merge };
}

export function useBulkAutomations() {
  return useMutation(
    useCallback(
      (selector: BulkSelector, action: BulkAction) => organizationService.bulk(selector, action),
      [],
    ),
  );
}
