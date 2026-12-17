import type { PaginatedResult } from '../../types/pagination';
import api from '../api/api';

export type WorkspaceKind = 'Folder' | 'Repository';
export type LocalChangesPolicy = 'IsolatedCopy' | 'Fail';

export interface WorkspaceResponse {
  id: string;
  name: string;
  description: string | null;
  path: string;
  kind: WorkspaceKind;
  baseBranch: string | null;
  localChangesPolicy: LocalChangesPolicy;
  available: boolean;
  createdAtUtc: string;
  updatedAtUtc: string;
}

export interface WorkspacePayload {
  name: string;
  path: string;
  description: string | null;
  baseBranch: string | null;
  localChangesPolicy: LocalChangesPolicy;
}

export const workspaceService = {
  async getAll(page = 1, pageSize = 100): Promise<PaginatedResult<WorkspaceResponse>> {
    const { data } = await api.get<PaginatedResult<WorkspaceResponse>>('/api/v1/workspaces', {
      params: { page, pageSize },
    });
    return data;
  },

  async create(payload: WorkspacePayload): Promise<WorkspaceResponse> {
    const { data } = await api.post<WorkspaceResponse>('/api/v1/workspaces', payload);
    return data;
  },

  async update(id: string, payload: WorkspacePayload): Promise<WorkspaceResponse> {
    const { data } = await api.put<WorkspaceResponse>(`/api/v1/workspaces/${id}`, payload);
    return data;
  },

  async remove(id: string): Promise<void> {
    await api.delete(`/api/v1/workspaces/${id}`);
  },
};
