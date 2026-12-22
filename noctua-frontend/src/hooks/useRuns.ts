import { useCallback } from 'react';
import { runService } from '../services/run/runService';
import type { ResumePayload, RunFilter, RunState } from '../types/run';
import { useOnReconnect, useRealtimeEvent } from '../contexts/RealtimeContext';
import { useFetch } from './useFetch';
import { useMutation } from './useMutation';

export const RUNS_PAGE_SIZE = 20;

// Histórico com filtros e paginação; muda ao vivo quando uma execução troca de estado (RunStateChanged).
export function useRuns(filter: RunFilter, page: number) {
  const { automationId, state, from, to, tag, folderId, includeSubfolders } = filter;
  const { data, loading, error, reload, refresh } = useFetch(
    () =>
      runService.getAll(
        { automationId, state, from, to, tag, folderId, includeSubfolders },
        page,
        RUNS_PAGE_SIZE,
      ),
    [automationId, state, from, to, tag, folderId, includeSubfolders, page],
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
  useRealtimeEvent('poll-attempt', (event) => {
    if (event.runId === id) refresh();
  });
  // A espera de um callback mudou (parou esperando, chegou, venceu ou foi prorrogada): a tela atualiza sozinha (RN-H32, RN-H38).
  useRealtimeEvent('callback-waiting', (event) => {
    if (event.runId === id) refresh();
  });
  useRealtimeEvent('callback-received', (event) => {
    if (event.runId === id) refresh();
  });
  useRealtimeEvent('callback-expired', (event) => {
    if (event.runId === id) refresh();
  });
  useRealtimeEvent('callback-extended', (event) => {
    if (event.runId === id) refresh();
  });
  useOnReconnect(refresh);

  return { run: data, loading, error, reload, refresh };
}

// Resumo de efeitos da aprovação pendente; só busca enquanto há uma (RN-S29). Troca de aprovação ou prazo recarrega.
export function useApprovalReview(
  runId: string,
  approvalId: string | null,
  expiresAtUtc: string | null,
) {
  const { data, loading, error } = useFetch(
    () => (approvalId ? runService.getApprovalReview(runId) : Promise.resolve(null)),
    [runId, approvalId, expiresAtUtc],
  );
  return { review: data, loading, error };
}

// Etapas a partir das quais uma execução terminada pode ser retomada (RN-E12); só busca depois que ela termina.
export function useResumeOptions(runId: string, enabled: boolean) {
  const { data, loading, error } = useFetch(
    () => (enabled ? runService.getResumeOptions(runId) : Promise.resolve(null)),
    [runId, enabled],
  );
  return { options: data?.steps ?? [], loading, error };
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
  const resume = useMutation(
    useCallback((id: string, payload: ResumePayload) => runService.resume(id, payload), []),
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
  const extendApproval = useMutation(
    useCallback((id: string, minutes: number) => runService.extendApproval(id, minutes), []),
  );
  const pollNow = useMutation(
    useCallback((id: string, stepRunId: string) => runService.pollNow(id, stepRunId), []),
  );
  const extendCallback = useMutation(
    useCallback((id: string, minutes: number) => runService.extendCallback(id, minutes), []),
  );
  const simulateCallback = useMutation(
    useCallback(
      (id: string, stepRunId: string, body: string) =>
        runService.simulateCallback(id, stepRunId, body),
      [],
    ),
  );
  return {
    runNow,
    runTest,
    cancel,
    rerun,
    resume,
    approve,
    reject,
    extendApproval,
    pollNow,
    extendCallback,
    simulateCallback,
  };
}
