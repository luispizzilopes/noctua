import { useCallback } from 'react';
import { runService } from '../services/run/runService';
import type { RunFilter, RunState } from '../types/run';
import { useOnReconnect, useRealtimeEvent } from '../contexts/RealtimeContext';
import { useFetch } from './useFetch';
import { useMutation } from './useMutation';

export const RUNS_PAGE_SIZE = 20;

// Histórico com filtros e paginação; muda ao vivo quando uma execução troca de estado (RunStateChanged).
export function useRuns(filter: RunFilter, page: number) {
  const { automationId, state, from, to, tag } = filter;
  const { data, loading, error, reload, refresh } = useFetch(
    () => runService.getAll({ automationId, state, from, to, tag }, page, RUNS_PAGE_SIZE),
    [automationId, state, from, to, tag, page],
  );

  useRealtimeEvent('RunStateChanged', refresh);
  useOnReconnect(refresh);

  return {
    runs: data?.items ?? [],
    totalCount: data?.totalCount ?? 0,
    totalPages: data?.totalPages ?? 0,
    loading,
    error,
    reload,
  };
}

// Uma execução; recarrega quando o estado dela muda.
export function useRun(id: string) {
  const { data, loading, error, reload, refresh } = useFetch(() => runService.getById(id), [id]);

  useRealtimeEvent('RunStateChanged', (event) => {
    if (event.runId === id) refresh();
  });
  useOnReconnect(refresh);

  return { run: data, loading, error, reload, refresh };
}

export function useRunResult(id: string, state: RunState | undefined) {
  // O resultado final só existe depois que a execução termina.
  const { data, loading, error } = useFetch(
    () => (state ? runService.getResult(id) : Promise.resolve(null)),
    [id, state],
  );
  return { result: data, loading, error };
}

export function useRunActions() {
  const runNow = useMutation(
    useCallback(
      (automationId: string, variables?: Record<string, string>) =>
        runService.runNow(automationId, variables),
      [],
    ),
  );
  const runTest = useMutation(
    useCallback(
      (automationId: string, variables?: Record<string, string>) =>
        runService.runTest(automationId, variables),
      [],
    ),
  );
  const cancel = useMutation(useCallback((id: string) => runService.cancel(id), []));
  const rerun = useMutation(
    useCallback((id: string, fromFailedStep: boolean) => runService.rerun(id, fromFailedStep), []),
  );
  const approve = useMutation(
    useCallback(
      (id: string, editedOutput?: { summary: string; fields?: unknown }) =>
        runService.approve(id, editedOutput),
      [],
    ),
  );
  const reject = useMutation(
    useCallback(
      (id: string, mode: 'End' | 'Redo', comment: string | null) =>
        runService.reject(id, mode, comment),
      [],
    ),
  );
  return { runNow, runTest, cancel, rerun, approve, reject };
}
