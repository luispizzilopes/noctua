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

export interface UsageWindow {
  utilization: number; // 0 a 1
  resetsAtUtc: string;
  // A janela já reiniciou desde a leitura: o uso voltou a zero.
  expired: boolean;
}

// Uso do plano do Claude como o próprio Claude Code informou na última chamada (sem credenciais).
export interface ClaudeUsage {
  fiveHour: UsageWindow | null;
  sevenDay: UsageWindow | null;
  capturedAtUtc: string | null;
}

export interface GitProfile {
  name: string | null;
  email: string | null;
}

export const instanceService = {
  async getClaudeUsage(): Promise<ClaudeUsage> {
    const { data } = await api.get<ClaudeUsage>('/api/v1/instance/claude/usage');
    return data;
  },

  // Faz uma chamada mínima ao Claude Code (uma fração ínfima do uso); só quando a pessoa pede.
  async refreshClaudeUsage(): Promise<ClaudeUsage> {
    const { data } = await api.post<ClaudeUsage>('/api/v1/instance/claude/usage/refresh');
    return data;
  },

  async getGitProfile(): Promise<GitProfile> {
    const { data } = await api.get<GitProfile>('/api/v1/instance/git-profile');
    return data;
  },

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

  // Token perdido: apaga o token atual (não exige token) e reabre a configuração inicial.
  async resetToken(): Promise<void> {
    await api.post('/api/v1/instance/token/reset');
  },

  // Chamada autenticada mínima, usada para validar um token informado.
  async checkAccess(): Promise<void> {
    await api.get('/api/v1/instance/health');
  },
};
