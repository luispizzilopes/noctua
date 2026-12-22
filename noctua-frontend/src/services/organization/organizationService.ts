import api from '../api/api';

// Pastas, etiquetas e ações em lote (RN-A17 a RN-A22).

export interface FolderResponse {
  id: string;
  name: string;
  parentId: string | null;
  path: string;
  depth: number;
}

export interface FolderNode extends FolderResponse {
  automationCount: number;
  totalAutomationCount: number;
  children: FolderNode[];
}

export interface FolderTree {
  folders: FolderNode[];
  unfiledCount: number;
  totalCount: number;
}

export interface DeleteFolderResponse {
  movedTo: string | null;
  movedAutomations: number;
  movedFolders: number;
}

export interface TagResponse {
  id: string;
  name: string;
  color: string | null;
  automationCount: number;
}

// `name` nulo mantém; `color` nulo mantém e texto vazio remove a cor.
export interface UpdateTagPayload {
  name?: string | null;
  color?: string | null;
}

export type BulkSelector =
  | { kind: 'Ids'; ids: string[] }
  | { kind: 'Folder'; folderId: string; includeSubfolders: boolean }
  | { kind: 'Tag'; tagId: string };

export type BulkAction =
  | { kind: 'Activate' }
  | { kind: 'Pause' }
  | { kind: 'Move'; folderId: string | null }
  | { kind: 'AddTag'; tag: string }
  | { kind: 'RemoveTag'; tag: string };

export type BulkOutcome = 'Done' | 'Skipped' | 'Failed';

export interface BulkItemResult {
  automationId: string;
  name: string;
  outcome: BulkOutcome;
  message: string | null;
}

export interface BulkResponse {
  total: number;
  done: number;
  skipped: number;
  failed: number;
  items: BulkItemResult[];
}

export const organizationService = {
  async getFolders(): Promise<FolderTree> {
    const { data } = await api.get<FolderTree>('/api/v1/folders');
    return data;
  },

  async createFolder(name: string, parentId: string | null): Promise<FolderResponse> {
    const { data } = await api.post<FolderResponse>('/api/v1/folders', { name, parentId });
    return data;
  },

  async renameFolder(id: string, name: string): Promise<FolderResponse> {
    const { data } = await api.put<FolderResponse>(`/api/v1/folders/${id}/name`, { name });
    return data;
  },

  async moveFolder(id: string, parentId: string | null): Promise<FolderResponse> {
    const { data } = await api.put<FolderResponse>(`/api/v1/folders/${id}/parent`, { parentId });
    return data;
  },

  async deleteFolder(id: string): Promise<DeleteFolderResponse> {
    const { data } = await api.delete<DeleteFolderResponse>(`/api/v1/folders/${id}`);
    return data;
  },

  async getTags(): Promise<TagResponse[]> {
    const { data } = await api.get<TagResponse[]>('/api/v1/tags');
    return data;
  },

  async updateTag(id: string, payload: UpdateTagPayload): Promise<TagResponse> {
    const { data } = await api.put<TagResponse>(`/api/v1/tags/${id}`, payload);
    return data;
  },

  async mergeTag(sourceId: string, targetId: string): Promise<TagResponse> {
    const { data } = await api.post<TagResponse>(`/api/v1/tags/${sourceId}/merge`, { targetId });
    return data;
  },

  async bulk(selector: BulkSelector, action: BulkAction): Promise<BulkResponse> {
    const { data } = await api.post<BulkResponse>('/api/v1/automations/bulk', { selector, action });
    return data;
  },
};
