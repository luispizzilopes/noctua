import type { PaginatedResult } from '../../types/pagination';
import { fetchAllPages } from '../../utils/pagination';
import api from '../api/api';

export type ClaudeEffort = 'Low' | 'Medium' | 'High' | 'XHigh' | 'Max';

export interface ModelProfileResponse {
  id: string;
  name: string;
  provider: string;
  model: string;
  effort: ClaudeEffort | null;
  maxTurns: number;
  fallbackModel: string | null;
  isDefault: boolean;
  createdAtUtc: string;
  updatedAtUtc: string;
}

export interface ModelProfilePayload {
  name: string;
  model: string;
  provider: string | null;
  effort: ClaudeEffort | null;
  maxTurns: number | null;
  fallbackModel: string | null;
}

export const modelProfileService = {
  // Todos os perfis, de todas as páginas.
  getAll(): Promise<PaginatedResult<ModelProfileResponse>> {
    return fetchAllPages(async (page, pageSize) => {
      const { data } = await api.get<PaginatedResult<ModelProfileResponse>>(
        '/api/v1/model-profiles',
        { params: { page, pageSize } },
      );
      return data;
    });
  },

  async getSuggestedModels(): Promise<string[]> {
    const { data } = await api.get<{ models: string[] }>('/api/v1/model-profiles/suggested-models');
    return data.models;
  },

  async create(payload: ModelProfilePayload): Promise<ModelProfileResponse> {
    const { data } = await api.post<ModelProfileResponse>('/api/v1/model-profiles', payload);
    return data;
  },

  async update(id: string, payload: ModelProfilePayload): Promise<ModelProfileResponse> {
    const { data } = await api.put<ModelProfileResponse>(`/api/v1/model-profiles/${id}`, payload);
    return data;
  },

  async setDefault(id: string): Promise<void> {
    await api.put(`/api/v1/model-profiles/${id}/default`);
  },

  async remove(id: string): Promise<void> {
    await api.delete(`/api/v1/model-profiles/${id}`);
  },
};
