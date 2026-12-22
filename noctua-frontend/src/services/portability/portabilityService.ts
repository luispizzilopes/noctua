import type {
  ActionType,
  DestinationKind,
  PendencyKind,
  PermissionSet,
  TriggerType,
  VariableDocument,
  WorkspaceKind,
} from '../../types/automation';
import type { StepHttp } from '../../types/automation';
import api from '../api/api';

export type ImportItemKind = 'Automation' | 'ModelProfile' | 'Board';
export type ImportAction = 'UseExisting' | 'Copy' | 'Replace';

export interface ImportDecision {
  kind: ImportItemKind;
  name: string;
  action: ImportAction;
  newName?: string | null;
}

export interface ImportConflict {
  existingName: string;
  actions: ImportAction[];
}

export interface ImportStepSummary {
  key: string;
  name: string;
  actionType: ActionType;
  instruction: string;
  modelProfile: string | null;
  workspace: string | null;
  permissions: PermissionSet;
  unrestricted: boolean;
  optional: boolean;
  repeats: boolean;
  links: number;
  /** Só na etapa HTTP: a requisição inteira, com segredos por nome (nunca valores). */
  http?: StepHttp | null;
}

export interface ImportTriggerSummary {
  type: TriggerType;
  description: string;
}

export interface PortablePendency {
  kind: PendencyKind;
  key: string;
  expects: WorkspaceKind | null;
  steps: string[];
}

export interface ImportAutomationSummary {
  name: string;
  description: string | null;
  tags: string[];
  variables: VariableDocument[];
  modelProfile: string | null;
  destination: { kind: DestinationKind; name: string } | null;
  steps: ImportStepSummary[];
  triggers: ImportTriggerSummary[];
  pendencies: PortablePendency[];
  allowedCommands: string[];
  allowedSites: string[];
  mcpServers: string[];
  unrestrictedSteps: string[];
  conflict: ImportConflict | null;
  warnings: string[];
}

export interface ImportProfileSummary {
  name: string;
  model: string;
  fallbackModel: string | null;
  conflict: ImportConflict | null;
}

export interface ImportBoardSummary {
  name: string;
  columns: string[];
  conflict: ImportConflict | null;
}

export interface ImportAnalysisResponse {
  formatVersion: number;
  noctuaVersion: string | null;
  author: string | null;
  exportedAt: string | null;
  analysisHash: string;
  automations: ImportAutomationSummary[];
  modelProfiles: ImportProfileSummary[];
  boards: ImportBoardSummary[];
  warnings: string[];
}

export interface ImportedItem {
  id: string;
  name: string;
  version: number | null;
}

export interface ImportResultResponse {
  createdAutomations: ImportedItem[];
  replacedAutomations: ImportedItem[];
  createdModelProfiles: string[];
  replacedModelProfiles: string[];
  reusedModelProfiles: string[];
  createdBoards: string[];
  reusedBoards: string[];
  warnings: string[];
}

export interface ExportPayload {
  automationIds?: string[];
  modelProfileIds?: string[];
  boardIds?: string[];
  includeDependencies: boolean;
}

export const portabilityService = {
  // Devolve o arquivo .noctua.json pronto para baixar e o nome sugerido pelo servidor.
  async exportPackage(payload: ExportPayload): Promise<{ blob: Blob; fileName: string }> {
    const response = await api.post<Blob>('/api/v1/portability/export', payload, {
      responseType: 'blob',
    });
    const disposition = String(response.headers['content-disposition'] ?? '');
    const match = /filename\*?=(?:UTF-8'')?"?([^";]+)"?/i.exec(disposition);
    return {
      blob: response.data,
      fileName: match ? decodeURIComponent(match[1]) : 'noctua.noctua.json',
    };
  },

  async analyzeImport(file: File): Promise<ImportAnalysisResponse> {
    const form = new FormData();
    form.append('file', file);
    const { data } = await api.post<ImportAnalysisResponse>(
      '/api/v1/portability/import/analyze',
      form,
      {
        headers: { 'Content-Type': 'multipart/form-data' },
      },
    );
    return data;
  },

  async confirmImport(
    file: File,
    analysisHash: string,
    decisions: ImportDecision[],
  ): Promise<ImportResultResponse> {
    const form = new FormData();
    form.append('file', file);
    form.append('analysisHash', analysisHash);
    form.append('decisions', JSON.stringify(decisions));
    const { data } = await api.post<ImportResultResponse>(
      '/api/v1/portability/import/confirm',
      form,
      {
        headers: { 'Content-Type': 'multipart/form-data' },
      },
    );
    return data;
  },
};
