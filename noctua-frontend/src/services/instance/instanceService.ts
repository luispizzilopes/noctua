import type { QueueStatus } from '../../types/realtime';
import api from '../api/api';

export interface PublicInstanceStatusResponse {
  configured: boolean;
}

export interface AccessTokenResponse {
  token: string;
}

export type ClaudeAccessMode = 'Account' | 'ApiKey';

export interface ClaudeCodeStatusResponse {
  installed: boolean;
  version: string | null;
  accessMode: ClaudeAccessMode;
  ready: boolean;
  message: string | null;
}

export interface AvailabilityResponse {
  startsWithSystem: boolean;
  mechanism: string | null;
  detail: string | null;
  warning: string | null;
}

export interface InstanceStatusResponse {
  version: string;
  dataFolder: string;
  timeZoneId: string;
  claudeCode: ClaudeCodeStatusResponse;
  queue: QueueStatus;
  availability: AvailabilityResponse | null;
}

export interface ClaudeModelTestResponse {
  accepted: boolean;
  effectiveModel: string | null;
  message: string;
}

export const instanceService = {
  async getStatus(): Promise<InstanceStatusResponse> {
    const { data } = await api.get<InstanceStatusResponse>('/api/v1/instance/status');
    return data;
  },

  async rotateToken(): Promise<AccessTokenResponse> {
    const { data } = await api.post<AccessTokenResponse>('/api/v1/instance/token/rotate');
    return data;
  },

  async testModel(model: string): Promise<ClaudeModelTestResponse> {
    const { data } = await api.post<ClaudeModelTestResponse>('/api/v1/instance/claude/test-model', {
      model,
    });
    return data;
  },

  async getPublicStatus(): Promise<PublicInstanceStatusResponse> {
    const { data } = await api.get<PublicInstanceStatusResponse>('/api/v1/instance/status/public');
    return data;
  },

  async setup(): Promise<AccessTokenResponse> {
    const { data } = await api.post<AccessTokenResponse>('/api/v1/instance/setup');
    return data;
  },

  // Chamada autenticada mínima, usada para validar um token informado.
  async checkAccess(): Promise<void> {
    await api.get('/api/v1/instance/health');
  },
};
