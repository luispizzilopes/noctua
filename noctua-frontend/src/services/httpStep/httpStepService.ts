import type { HttpPair, StepHttp } from '../../types/automation';
import api from '../api/api';

export interface HttpPreviewPayload {
  http: StepHttp;
  /** Nome da variável → valor de exemplo. */
  variables?: Record<string, string>;
  /** Chave da etapa → retorno de exemplo (objeto JSON), para {etapas.chave.campo}. */
  steps?: Record<string, unknown>;
  item?: string | null;
  /** Obrigatória fora de GET (RN-H14). */
  confirmed?: boolean;
}

export interface HttpPreviewRequestView {
  method: string;
  url: string;
  headers: HttpPair[];
  body: string | null;
}

export interface HttpPreviewResponseView {
  status: number;
  headers: HttpPair[];
  body: string;
  truncated: boolean;
  durationMs: number;
  accepted: boolean;
}

export interface HttpPreviewFailure {
  kind: 'Configuration' | 'Temporary' | 'Permanent';
  message: string;
}

// Request e response voltam mascarados (RN-H04, RN-H12). Sem `response`, `failure` diz por quê.
export interface HttpPreviewResult {
  request: HttpPreviewRequestView | null;
  response: HttpPreviewResponseView | null;
  failure: HttpPreviewFailure | null;
}

export const httpStepService = {
  async preview(payload: HttpPreviewPayload): Promise<HttpPreviewResult> {
    const { data } = await api.post<HttpPreviewResult>('/api/v1/http-steps/preview', payload);
    return data;
  },
};
