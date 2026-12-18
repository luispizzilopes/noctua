import type { AutomationResponse } from '../automation/automationService';
import type { ImportAnalysisResponse } from '../portability/portabilityService';
import type { WorkspaceKind } from '../../types/automation';
import api from '../api/api';

export interface PathNeed {
  key: string;
  label: string;
  expects: WorkspaceKind;
}

// Só fatos sobre o caminho; o conteúdo da pasta nunca é lido (RN-I04).
export interface PathFacts {
  key: string;
  path: string;
  kind: WorkspaceKind;
  name: string;
  defaultBranch: string | null;
  projectFiles: string[];
}

export interface Proposal {
  fileContent: string;
  analysis: ImportAnalysisResponse;
  opensPullRequests: boolean;
}

export type ReplyKind = 'question' | 'proposal';

export interface AssistantReply {
  kind: ReplyKind;
  message: string;
  suggestions: string[];
  needs: PathNeed[];
  proposal: Proposal | null;
}

export interface AssistantMessagePayload {
  role: 'User' | 'Assistant';
  content: string;
}

export interface AssistantPathPayload {
  key: string;
  path: string;
}

export interface CreateFromAssistantPayload {
  fileContent: string;
  analysisHash: string;
  paths: AssistantPathPayload[];
  opensPullRequests: boolean;
  newName?: string;
  // Edição: aplica a proposta por cima dessa automação em vez de criar uma nova (RN-I10).
  automationId?: string;
}

export const assistantService = {
  // O histórico inteiro vai a cada turno: o servidor não guarda a conversa. Abortar o sinal cancela o Claude.
  async sendMessage(
    messages: AssistantMessagePayload[],
    paths: AssistantPathPayload[],
    signal?: AbortSignal,
    automationId?: string,
  ): Promise<AssistantReply> {
    const { data } = await api.post<AssistantReply>(
      '/api/v1/automation-assistant/messages',
      { messages, paths, automationId },
      { signal },
    );
    return data;
  },

  async validatePath(key: string, path: string, expects?: WorkspaceKind): Promise<PathFacts> {
    const { data } = await api.post<PathFacts>('/api/v1/automation-assistant/paths/validate', {
      key,
      path,
      expects,
    });
    return data;
  },

  async create(payload: CreateFromAssistantPayload): Promise<AutomationResponse> {
    const { data } = await api.post<AutomationResponse>(
      '/api/v1/automation-assistant/create',
      payload,
    );
    return data;
  },
};

// Limites do servidor (AssistantErrors): a tela avisa antes de estourar.
export const ASSISTANT_MAX_MESSAGES = 24;
export const ASSISTANT_MAX_CHARS = 20_000;
