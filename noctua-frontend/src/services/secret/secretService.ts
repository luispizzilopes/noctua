import type { PaginatedResult } from '../../types/pagination';
import api from '../api/api';

export interface SecretResponse {
  name: string;
  description: string | null;
  readable: boolean;
  createdAtUtc: string;
  updatedAtUtc: string;
}

export interface CreateSecretPayload {
  name: string;
  value: string;
  description: string | null;
}

// O valor só vai se preenchido; o backend nunca o devolve (RN-P06, RN-P07).
export interface UpdateSecretPayload {
  value: string | null;
  description: string | null;
}

export const secretService = {
  async getAll(page = 1, pageSize = 100): Promise<PaginatedResult<SecretResponse>> {
    const { data } = await api.get<PaginatedResult<SecretResponse>>('/api/v1/secrets', {
      params: { page, pageSize },
    });
    return data;
  },

  async create(payload: CreateSecretPayload): Promise<SecretResponse> {
    const { data } = await api.post<SecretResponse>('/api/v1/secrets', payload);
    return data;
  },

  async update(name: string, payload: UpdateSecretPayload): Promise<SecretResponse> {
    const { data } = await api.put<SecretResponse>(
      `/api/v1/secrets/${encodeURIComponent(name)}`,
      payload,
    );
    return data;
  },

  async remove(name: string): Promise<void> {
    await api.delete(`/api/v1/secrets/${encodeURIComponent(name)}`);
  },
};
