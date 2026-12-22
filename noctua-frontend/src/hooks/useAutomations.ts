import { useCallback } from 'react';
import { automationService, type AutomationFilter } from '../services/automation/automationService';
import { useFetch } from './useFetch';
import { useMutation } from './useMutation';

export function useAutomations(filter: AutomationFilter) {
  const { status, tag, search, folderId, includeSubfolders, unfiled } = filter;
  const { data, loading, error, reload } = useFetch(
    () => automationService.getAll({ status, tag, search, folderId, includeSubfolders, unfiled }),
    [status, tag, search, folderId, includeSubfolders, unfiled],
  );
  return { automations: data?.items ?? [], total: data?.totalCount ?? 0, loading, error, reload };
}

export function useAutomationTemplates() {
  const { data, loading, error } = useFetch(() => automationService.getTemplates(), []);
  return { templates: data ?? [], loading, error };
}

export function useAutomationActions() {
  const activate = useMutation(useCallback((id: string) => automationService.activate(id), []));
  const pause = useMutation(
    useCallback(
      (id: string, cancelRunning: boolean) => automationService.pause(id, cancelRunning),
      [],
    ),
  );
  const resume = useMutation(useCallback((id: string) => automationService.resume(id), []));
  const archive = useMutation(useCallback((id: string) => automationService.archive(id), []));
  const unarchive = useMutation(useCallback((id: string) => automationService.unarchive(id), []));
  const duplicate = useMutation(useCallback((id: string) => automationService.duplicate(id), []));
  const remove = useMutation(
    useCallback(
      (id: string, keepHistory: boolean) => automationService.remove(id, keepHistory),
      [],
    ),
  );
  const createFromTemplate = useMutation(
    useCallback(
      (key: string, name?: string) => automationService.createFromTemplate(key, name),
      [],
    ),
  );
  return { activate, pause, resume, archive, unarchive, duplicate, remove, createFromTemplate };
}
