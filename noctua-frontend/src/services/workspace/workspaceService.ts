import type { PaginatedResult } from '../../types/pagination';
import { fetchAllPages } from '../../utils/pagination';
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

export interface PickedFolder {
  path: string | null;
}

export interface WorkspacePathInfo {
  path: string;
  suggestedName: string;
  kind: WorkspaceKind;
  defaultBranch: string | null;
  branches: string[];
}

export const workspaceService = {
  // Todos os espaços de trabalho, de todas as páginas.
  getAll(): Promise<PaginatedResult<WorkspaceResponse>> {
    return fetchAllPages(async (page, pageSize) => {
      const { data } = await api.get<PaginatedResult<WorkspaceResponse>>('/api/v1/workspaces', {
        params: { page, pageSize },
      });
      return data;
    });
  },

  // Abre o Finder/Explorer na máquina do Noctua; `path` vem nulo se a pessoa cancelar.
  async pickFolder(): Promise<PickedFolder> {
    const { data } = await api.post<PickedFolder>('/api/v1/workspaces/pick-folder');
    return data;
  },

  // Confere a pasta sem cadastrar: com .git ela é um repositório.
  async inspect(path: string): Promise<WorkspacePathInfo> {
    const { data } = await api.get<WorkspacePathInfo>('/api/v1/workspaces/inspect', {
      params: { path },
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
