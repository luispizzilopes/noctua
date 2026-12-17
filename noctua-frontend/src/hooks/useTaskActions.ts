import { useCallback } from 'react';
import { taskService, type TaskKind } from '../services/task/taskService';
import type { RejectMode } from '../types/run';
import { useFetch } from './useFetch';
import { useMutation } from './useMutation';

// O que dá para fazer a partir da tarefa: abrir a execução, aprovar, rejeitar, reexecutar (RN-K06, RN-K11).
export function useTaskActionsInfo(kind: TaskKind, id: string) {
  const { data, loading, error, reload } = useFetch(
    () => taskService.getActions(kind, id),
    [kind, id],
  );
  return { actions: data, loading, error, reload };
}

export function useTaskMutations(kind: TaskKind, id: string) {
  const approve = useMutation(useCallback(() => taskService.approve(kind, id), [kind, id]));
  const reject = useMutation(
    useCallback(
      (mode: RejectMode, comment: string | null) => taskService.reject(kind, id, mode, comment),
      [kind, id],
    ),
  );
  const rerun = useMutation(
    useCallback(
      (fromFailedStep: boolean) => taskService.rerun(kind, id, fromFailedStep),
      [kind, id],
    ),
  );
  const trigger = useMutation(
    useCallback(
      (automationId: string) => taskService.triggerAutomation(kind, id, automationId),
      [kind, id],
    ),
  );
  return { approve, reject, rerun, trigger };
}
