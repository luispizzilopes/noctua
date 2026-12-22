import type {
  AutomationDocument,
  AutomationStatus,
  DestinationRef,
  PendencyKind,
  WorkspaceKind,
} from '../../types/automation';
import type { PaginatedResult } from '../../types/pagination';
import { fetchAllPages } from '../../utils/pagination';
import api from '../api/api';

export interface ProblemResponse {
  field: string;
  message: string;
}

export interface PendencyResponse {
  id: string;
  kind: PendencyKind;
  key: string;
  expects: WorkspaceKind | null;
  steps: string[];
}

export interface AutomationResponse {
  id: string;
  status: AutomationStatus;
  currentVersion: number;
  everActivated: boolean;
  hasUnrestrictedStep: boolean;
  createdAtUtc: string;
  updatedAtUtc: string;
  definition: AutomationDocument;
  activationProblems: ProblemResponse[];
  pendencies: PendencyResponse[];
  folderId: string | null;
}

export interface AutomationSummaryResponse {
  id: string;
  name: string;
  description: string | null;
  tags: string[];
  status: AutomationStatus;
  currentVersion: number;
  stepCount: number;
  triggerCount: number;
  destination: DestinationRef | null;
  hasUnrestrictedStep: boolean;
  createdAtUtc: string;
  updatedAtUtc: string;
  folderId: string | null;
}

export interface AutomationTemplateResponse {
  key: string;
  name: string;
  description: string | null;
  stepCount: number;
}

export interface OccurrenceResponse {
  atUtc: string;
  localAt: string;
  timeZoneId: string;
  triggerId: string;
}

export interface NextOccurrencesResponse {
  automationId: string;
  timeZoneId: string;
  occurrences: OccurrenceResponse[];
}

export interface AutomationVersionResponse {
  number: number;
  createdAtUtc: string;
  isCurrent: boolean;
}

export type DiffScope = 'Automation' | 'Step' | 'Link' | 'Trigger';
export type DiffKind = 'Added' | 'Removed' | 'Changed';

export interface FieldChange {
  field: string;
  before: string | null;
  after: string | null;
}

export interface DiffEntry {
  scope: DiffScope;
  kind: DiffKind;
  subject: string;
  id: string | null;
  fields: FieldChange[];
}

export interface AutomationFilter {
  status?: AutomationStatus;
  tag?: string;
  search?: string;
  // Pasta (com subpastas, a menos que `includeSubfolders` seja falso) ou só as sem pasta (RN-A22).
  folderId?: string;
  includeSubfolders?: boolean;
  unfiled?: boolean;
}

export const automationService = {
  // Todas as automações do filtro, de todas as páginas (a lista conta e filtra por estado no cliente).
  getAll(filter: AutomationFilter = {}): Promise<PaginatedResult<AutomationSummaryResponse>> {
    return fetchAllPages(async (page, pageSize) => {
      const { data } = await api.get<PaginatedResult<AutomationSummaryResponse>>(
        '/api/v1/automations',
        { params: { ...filter, page, pageSize } },
      );
      return data;
    });
  },

  async getTemplates(): Promise<AutomationTemplateResponse[]> {
    const { data } = await api.get<AutomationTemplateResponse[]>('/api/v1/automations/templates');
    return data;
  },

  async getById(id: string): Promise<AutomationResponse> {
    const { data } = await api.get<AutomationResponse>(`/api/v1/automations/${id}`);
    return data;
  },

  async getNextOccurrences(id: string): Promise<NextOccurrencesResponse> {
    const { data } = await api.get<NextOccurrencesResponse>(
      `/api/v1/automations/${id}/next-occurrences`,
    );
    return data;
  },

  async create(document: AutomationDocument): Promise<AutomationResponse> {
    const { data } = await api.post<AutomationResponse>('/api/v1/automations', document);
    return data;
  },

  async createFromTemplate(templateKey: string, name?: string): Promise<AutomationResponse> {
    const { data } = await api.post<AutomationResponse>('/api/v1/automations/from-template', {
      templateKey,
      name,
    });
    return data;
  },

  async update(id: string, document: AutomationDocument): Promise<AutomationResponse> {
    const { data } = await api.put<AutomationResponse>(`/api/v1/automations/${id}`, document);
    return data;
  },

  async duplicate(id: string): Promise<AutomationResponse> {
    const { data } = await api.post<AutomationResponse>(`/api/v1/automations/${id}/duplicate`);
    return data;
  },

  async remove(id: string, keepHistory: boolean): Promise<void> {
    await api.delete(`/api/v1/automations/${id}`, { data: { confirm: true, keepHistory } });
  },

  async activate(id: string): Promise<AutomationResponse> {
    const { data } = await api.post<AutomationResponse>(`/api/v1/automations/${id}/activate`);
    return data;
  },

  async pause(id: string, cancelRunning: boolean): Promise<AutomationResponse> {
    const { data } = await api.post<AutomationResponse>(`/api/v1/automations/${id}/pause`, null, {
      params: { cancelRunning },
    });
    return data;
  },

  async resume(id: string): Promise<AutomationResponse> {
    const { data } = await api.post<AutomationResponse>(`/api/v1/automations/${id}/resume`);
    return data;
  },

  async archive(id: string): Promise<AutomationResponse> {
    const { data } = await api.post<AutomationResponse>(`/api/v1/automations/${id}/archive`);
    return data;
  },

  async unarchive(id: string): Promise<AutomationResponse> {
    const { data } = await api.post<AutomationResponse>(`/api/v1/automations/${id}/unarchive`);
    return data;
  },

  async resolvePendency(
    id: string,
    pendencyId: string,
    workspaceId: string | null,
  ): Promise<AutomationResponse> {
    const { data } = await api.post<AutomationResponse>(
      `/api/v1/automations/${id}/pendencies/${pendencyId}/resolve`,
      workspaceId ? { workspaceId } : {},
    );
    return data;
  },

  async getVersions(id: string): Promise<AutomationVersionResponse[]> {
    const { data } = await api.get<AutomationVersionResponse[]>(
      `/api/v1/automations/${id}/versions`,
    );
    return data;
  },

  async diffVersions(id: string, from: number, to: number): Promise<DiffEntry[]> {
    const { data } = await api.get<DiffEntry[]>(`/api/v1/automations/${id}/versions/diff`, {
      params: { from, to },
    });
    return data;
  },

  async restoreVersion(id: string, number: number): Promise<AutomationResponse> {
    const { data } = await api.post<AutomationResponse>(
      `/api/v1/automations/${id}/versions/${number}/restore`,
    );
    return data;
  },
};
