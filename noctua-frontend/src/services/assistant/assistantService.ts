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

export interface AssistantPathPayload {
  key: string;
  path: string;
}

export type ProposalState =
  'None' | 'Pending' | 'Applying' | 'Applied' | 'Discarded' | 'Superseded';

export interface ConversationSummary {
  id: string;
  title: string;
  // Alvo da conversa: vazio = criar uma automação nova; preenchido = editar essa. O Claude o deduz pela conversa (RN-I15).
  targetAutomationId: string | null;
  targetAutomationName: string | null;
  targetMissing: boolean;
  createdAtUtc: string;
  updatedAtUtc: string;
}

export interface ConversationMessage {
  id: string;
  role: 'User' | 'Assistant';
  content: string;
  reply: AssistantReply | null;
  proposalState: ProposalState;
  createdAtUtc: string;
  appliedAtUtc: string | null;
  appliedAutomationId: string | null;
}

export interface Conversation extends ConversationSummary {
  paths: PathFacts[];
  messages: ConversationMessage[];
  limitReached: boolean;
}

// O que o envio gravou: a mensagem do usuário e a resposta, já com ids do servidor.
export interface ConversationExchange {
  title: string;
  user: ConversationMessage;
  assistant: ConversationMessage;
  paths: PathFacts[];
  limitReached: boolean;
  // O alvo atual: o Claude pode tê-lo deduzido nesta resposta (RN-I15).
  targetAutomationId: string | null;
  targetAutomationName: string | null;
}

const base = '/api/v1/assistant/conversations';

// As conversas ficam gravadas no servidor (RN-I14): o cliente manda só a mensagem nova.
export const assistantService = {
  async list(): Promise<ConversationSummary[]> {
    const { data } = await api.get<{ items: ConversationSummary[] }>(base, {
      params: { pageSize: 100 },
    });
    return data.items;
  },

  async get(id: string): Promise<Conversation> {
    const { data } = await api.get<Conversation>(`${base}/${id}`);
    return data;
  },

  async create(automationId?: string | null): Promise<Conversation> {
    const { data } = await api.post<Conversation>(base, { automationId: automationId ?? null });
    return data;
  },

  async rename(id: string, title: string): Promise<ConversationSummary> {
    const { data } = await api.patch<ConversationSummary>(`${base}/${id}`, { title });
    return data;
  },

  async remove(id: string): Promise<void> {
    await api.delete(`${base}/${id}`);
  },

  // Abortar o sinal cancela o Claude; nada é gravado.
  async sendMessage(
    id: string,
    content: string,
    paths: AssistantPathPayload[],
    signal?: AbortSignal,
  ): Promise<ConversationExchange> {
    const { data } = await api.post<ConversationExchange>(
      `${base}/${id}/messages`,
      { content, paths },
      { signal },
    );
    return data;
  },

  async validatePath(
    id: string,
    key: string,
    path: string,
    expects?: WorkspaceKind,
  ): Promise<PathFacts> {
    const { data } = await api.post<PathFacts>(`${base}/${id}/paths/validate`, {
      key,
      path,
      expects,
    });
    return data;
  },

  async removePath(id: string, key: string): Promise<void> {
    await api.delete(`${base}/${id}/paths/${encodeURIComponent(key)}`);
  },

  async discard(id: string, messageId: string): Promise<ConversationMessage> {
    const { data } = await api.post<ConversationMessage>(
      `${base}/${id}/messages/${messageId}/discard`,
    );
    return data;
  },

  // Vale uma única vez por proposta: repetir responde 409 (RN-I17).
  async apply(id: string, messageId: string, newName?: string): Promise<AutomationResponse> {
    const { data } = await api.post<AutomationResponse>(
      `${base}/${id}/messages/${messageId}/apply`,
      {
        newName,
      },
    );
    return data;
  },
};

// Limites do servidor (AssistantConversation): a tela avisa antes de estourar.
export const ASSISTANT_MAX_MESSAGES = 24;
export const ASSISTANT_MAX_CHARS = 20_000;
