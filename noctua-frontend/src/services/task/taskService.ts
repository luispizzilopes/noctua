import type { RejectMode, RunResponse, RunState } from '../../types/run';
import api from '../api/api';

// "card" ou "todo-item", como aparece na rota (Application/Modules/Execution/Tasks/TaskLookup.cs).
export type TaskKind = 'card' | 'todo-item';

export interface RelatedRunResponse {
  runId: string;
  relation: string;
}

export interface TaskActionsResponse {
  runId: string | null;
  automationId: string | null;
  runState: RunState | null;
  canOpenRun: boolean;
  canApprove: boolean;
  canReject: boolean;
  canRerun: boolean;
  approvalExpiresAtUtc: string | null;
  relatedRuns: RelatedRunResponse[];
}

export const taskService = {
  async getActions(kind: TaskKind, id: string): Promise<TaskActionsResponse> {
    const { data } = await api.get<TaskActionsResponse>(`/api/v1/tasks/${kind}/${id}/actions`);
    return data;
  },

  async approve(kind: TaskKind, id: string): Promise<RunResponse> {
    const { data } = await api.post<RunResponse>(`/api/v1/tasks/${kind}/${id}/approve`, {});
    return data;
  },

  async reject(
    kind: TaskKind,
    id: string,
    mode: RejectMode,
    comment: string | null,
  ): Promise<RunResponse> {
    const { data } = await api.post<RunResponse>(`/api/v1/tasks/${kind}/${id}/reject`, {
      mode,
      comment,
    });
    return data;
  },

  async rerun(kind: TaskKind, id: string, fromFailedStep: boolean): Promise<RunResponse> {
    const { data } = await api.post<RunResponse>(`/api/v1/tasks/${kind}/${id}/rerun`, {
      fromFailedStep,
    });
    return data;
  },

  // Dispara outra automação usando a tarefa como entrada (RN-K11).
  async triggerAutomation(kind: TaskKind, id: string, automationId: string): Promise<RunResponse> {
    const { data } = await api.post<RunResponse>(`/api/v1/tasks/${kind}/${id}/trigger-automation`, {
      automationId,
    });
    return data;
  },
};
