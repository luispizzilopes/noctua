import api from '../api/api';

export interface PublicInstanceStatusResponse {
  configured: boolean;
}

export interface AccessTokenResponse {
  token: string;
}

export const instanceService = {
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
