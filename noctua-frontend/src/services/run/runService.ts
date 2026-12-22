import type { PaginatedResult } from '../../types/pagination';
import type {
  ApprovalReviewResponse,
  LogEntry,
  RejectMode,
  ResumeOptionsResponse,
  ResumePayload,
  RunFilter,
  RunResponse,
  RunResult,
  RunSummaryResponse,
} from '../../types/run';
import type { QueueStatus } from '../../types/realtime';
import api from '../api/api';

interface RawLogEntry {
  timestampUtc: string;
  stepRunId: string;
  attempt: number;
  type: string;
  payload: Record<string, unknown>;
}

export interface EditedOutput {
  summary: string;
  fields?: unknown;
}

export const runService = {
  async getAll(
    filter: RunFilter = {},
    page = 1,
    pageSize = 20,
  ): Promise<PaginatedResult<RunSummaryResponse>> {
    const { data } = await api.get<PaginatedResult<RunSummaryResponse>>('/api/v1/runs', {
      params: { ...filter, page, pageSize },
    });
    return data;
  },

  async getById(id: string): Promise<RunResponse> {
    const { data } = await api.get<RunResponse>(`/api/v1/runs/${id}`);
    return data;
  },

  async getResult(id: string): Promise<RunResult> {
    const { data } = await api.get<RunResult>(`/api/v1/runs/${id}/result`);
    return data;
  },

  async getLog(id: string, page = 1, pageSize = 100): Promise<PaginatedResult<LogEntry>> {
    const { data } = await api.get<PaginatedResult<RawLogEntry>>(`/api/v1/runs/${id}/log`, {
      params: { page, pageSize },
    });
    return {
      ...data,
      items: data.items.map((entry) => ({
        timestamp: entry.timestampUtc,
        stepRunId: entry.stepRunId,
        attempt: entry.attempt,
        type: entry.type,
        payload: entry.payload,
      })),
    };
  },

  async getQueue(): Promise<QueueStatus> {
    const { data } = await api.get<QueueStatus>('/api/v1/runs/queue');
    return data;
  },

  async runNow(automationId: string, variables?: Record<string, string>): Promise<RunResponse> {
    const { data } = await api.post<RunResponse>(`/api/v1/automations/${automationId}/run-now`, {
      variables,
    });
    return data;
  },

  async runTest(automationId: string, variables?: Record<string, string>): Promise<RunResponse> {
    const { data } = await api.post<RunResponse>(`/api/v1/automations/${automationId}/test`, {
      variables,
    });
    return data;
  },

  async cancel(id: string): Promise<RunResponse> {
    const { data } = await api.post<RunResponse>(`/api/v1/runs/${id}/cancel`);
    return data;
  },

  // "Consultar agora": antecipa a próxima consulta; 409 se há consulta em andamento ou a última foi há menos de 5 s (RN-H25).
  async pollNow(id: string, stepRunId: string): Promise<void> {
    await api.post(`/api/v1/runs/${id}/steps/${stepRunId}/poll-now`);
  },

  // Prorroga a espera de um callback pendente, de 1 minuto a 30 dias por vez, até o limite da etapa (RN-H32); 409 se já concluiu.
  async extendCallback(id: string, minutes: number): Promise<{ expiresAtUtc: string }> {
    const { data } = await api.post<{ expiresAtUtc: string }>(
      `/api/v1/runs/${id}/callback/extend`,
      {
        minutes,
      },
    );
    return data;
  },

  // Callback manual (RN-H40): consome o token de verdade e fica registrado com o usuário; dispensa a validação do remetente.
  async simulateCallback(id: string, stepRunId: string, body: string): Promise<void> {
    await api.post(`/api/v1/runs/${id}/steps/${stepRunId}/callback/simulate`, { body });
  },

  async rerun(id: string, fromFailedStep: boolean): Promise<RunResponse> {
    const { data } = await api.post<RunResponse>(`/api/v1/runs/${id}/rerun`, { fromFailedStep });
    return data;
  },

  async getResumeOptions(id: string): Promise<ResumeOptionsResponse> {
    const { data } = await api.get<ResumeOptionsResponse>(`/api/v1/runs/${id}/resume-options`);
    return data;
  },

  async resume(id: string, payload: ResumePayload): Promise<RunResponse> {
    const { data } = await api.post<RunResponse>(`/api/v1/runs/${id}/resume`, payload);
    return data;
  },

  async approve(id: string, editedOutput?: EditedOutput): Promise<RunResponse> {
    const { data } = await api.post<RunResponse>(`/api/v1/runs/${id}/approval/approve`, {
      editedOutput,
    });
    return data;
  },

  async extendApproval(id: string, minutes: number): Promise<RunResponse> {
    const { data } = await api.post<RunResponse>(`/api/v1/runs/${id}/approval/extend`, { minutes });
    return data;
  },

  async getApprovalReview(id: string): Promise<ApprovalReviewResponse> {
    const { data } = await api.get<ApprovalReviewResponse>(`/api/v1/runs/${id}/approval/review`);
    return data;
  },

  async reject(id: string, mode: RejectMode, comment: string | null): Promise<RunResponse> {
    const { data } = await api.post<RunResponse>(`/api/v1/runs/${id}/approval/reject`, {
      mode,
      comment,
    });
    return data;
  },
};
