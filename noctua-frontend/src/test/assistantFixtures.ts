import type {
  AssistantReply,
  Conversation,
  ConversationExchange,
  ConversationMessage,
  PathFacts,
  ProposalState,
} from '../services/assistant/assistantService';

let counter = 0;
const id = (prefix: string) => `${prefix}-${++counter}`;

export function conversation(overrides: Partial<Conversation> = {}): Conversation {
  return {
    id: 'c1',
    title: 'Nova conversa',
    targetAutomationId: null,
    targetAutomationName: null,
    targetMissing: false,
    createdAtUtc: '2026-12-23T10:00:00Z',
    updatedAtUtc: '2026-12-23T10:00:00Z',
    paths: [],
    messages: [],
    limitReached: false,
    ...overrides,
  };
}

export function message(
  role: 'User' | 'Assistant',
  content: string,
  reply: AssistantReply | null = null,
  proposalState: ProposalState = 'None',
): ConversationMessage {
  return {
    id: id('m'),
    role,
    content,
    reply,
    proposalState,
    createdAtUtc: '2026-12-23T10:00:00Z',
    appliedAtUtc: null,
    appliedAutomationId: null,
  };
}

// O que o servidor devolve ao gravar uma troca: a mensagem do usuário e a resposta do Claude (proposta nasce pendente).
export function exchange(
  userText: string,
  reply: AssistantReply,
  paths: PathFacts[] = [],
  target: { id: string; name: string } | null = null,
): ConversationExchange {
  return {
    title: userText.slice(0, 60),
    user: message('User', userText),
    assistant: message('Assistant', reply.message, reply, reply.proposal ? 'Pending' : 'None'),
    paths,
    limitReached: false,
    targetAutomationId: target?.id ?? null,
    targetAutomationName: target?.name ?? null,
  };
}
