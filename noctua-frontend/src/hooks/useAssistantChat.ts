import { useCallback, useEffect, useMemo, useRef, useState } from 'react';
import type { AutomationResponse } from '../services/automation/automationService';
import {
  ASSISTANT_MAX_CHARS,
  ASSISTANT_MAX_MESSAGES,
  assistantService,
  type AssistantReply,
  type Conversation,
  type ConversationMessage,
  type ConversationSummary,
  type PathFacts,
  type ProposalState,
} from '../services/assistant/assistantService';
import type { WorkspaceKind } from '../types/automation';
import { extractApiError } from '../utils/apiError';
import { useMutation } from './useMutation';

export interface ChatMessage {
  id: string;
  role: 'user' | 'assistant';
  text: string;
  reply?: AssistantReply;
  proposalState: ProposalState;
  appliedAtUtc: string | null;
  appliedAutomationId: string | null;
}

const toChat = (message: ConversationMessage): ChatMessage => ({
  id: message.id,
  role: message.role === 'User' ? 'user' : 'assistant',
  text: message.content,
  reply: message.reply ?? undefined,
  proposalState: message.proposalState,
  appliedAtUtc: message.appliedAtUtc,
  appliedAutomationId: message.appliedAutomationId,
});

const byKey = (paths: PathFacts[]) => Object.fromEntries(paths.map((p) => [p.key, p]));

// Conversa gravada no servidor (RN-I14): a tela só guarda o que veio de lá. `routeId` vazio = conversa nova, que só é criada no servidor
// quando há o que gravar (primeira mensagem ou primeiro caminho). `targetAutomationId` é o alvo escolhido antes disso (RN-I15).
export function useAssistantChat(routeId?: string, targetAutomationId?: string | null) {
  const [conversation, setConversation] = useState<ConversationSummary | null>(null);
  const [messages, setMessages] = useState<ChatMessage[]>([]);
  const [paths, setPaths] = useState<Record<string, PathFacts>>({});
  const [serverLimit, setServerLimit] = useState(false);
  const [loading, setLoading] = useState(false);
  const [loadError, setLoadError] = useState<string | null>(null);
  const [sending, setSending] = useState(false);
  const [error, setError] = useState<string | null>(null);
  const controller = useRef<AbortController | null>(null);
  const currentId = useRef<string | null>(null);
  const nextTemp = useRef(1);
  const targetRef = useRef<string | null>(null);
  const routeRef = useRef(routeId);
  routeRef.current = routeId;
  // Id da conversa que acabou de ganhar a primeira troca numa tela sem endereço: a página a leva para /assistant/:id.
  const [announced, setAnnounced] = useState<string | null>(null);

  const totalChars = useMemo(
    () => messages.reduce((sum, message) => sum + message.text.length, 0),
    [messages],
  );
  const limitReached =
    serverLimit ||
    messages.length >= ASSISTANT_MAX_MESSAGES - 1 ||
    totalChars >= ASSISTANT_MAX_CHARS - 500;

  const apply = useCallback((loaded: Conversation) => {
    currentId.current = loaded.id;
    setConversation(loaded);
    setMessages(loaded.messages.map(toChat));
    setPaths(byKey(loaded.paths));
    setServerLimit(loaded.limitReached);
  }, []);

  const clear = useCallback(() => {
    controller.current?.abort();
    currentId.current = null;
    setConversation(null);
    setMessages([]);
    setPaths({});
    setServerLimit(false);
    setError(null);
    setLoadError(null);
    setSending(false);
    setAnnounced(null);
  }, []);

  const load = useCallback(
    async (id: string) => {
      setLoading(true);
      setLoadError(null);
      try {
        apply(await assistantService.get(id));
      } catch (err) {
        clear();
        setLoadError(extractApiError(err));
      } finally {
        setLoading(false);
      }
    },
    [apply, clear],
  );

  useEffect(() => {
    targetRef.current = conversation?.targetAutomationId ?? null;
  }, [conversation]);

  // Trocar de conversa na rota carrega a outra; a que acabou de ser criada aqui já está em memória e não recarrega.
  useEffect(() => {
    if (!routeId) clear();
    else if (routeId !== currentId.current) void load(routeId);
  }, [routeId, clear, load]);

  const lastReply = useMemo(() => {
    const last = messages[messages.length - 1];
    return last?.role === 'assistant' ? (last.reply ?? null) : null;
  }, [messages]);

  // A única proposta que ainda pode ser aplicada (RN-I16).
  const pendingProposal = useMemo(
    () =>
      [...messages].reverse().find((m) => m.proposalState === 'Pending' && m.reply?.proposal) ??
      null,
    [messages],
  );

  async function ensureConversation(): Promise<string> {
    if (currentId.current) return currentId.current;
    const created = await assistantService.create(targetAutomationId);
    currentId.current = created.id;
    setConversation(created);
    return created.id;
  }

  const send = useCallback(
    async (text: string, extraPaths: Record<string, PathFacts> = {}): Promise<boolean> => {
      const content = text.trim();
      if (!content || sending) return false;

      const temp: ChatMessage = {
        id: `temp-${nextTemp.current++}`,
        role: 'user',
        text: content,
        proposalState: 'None',
        appliedAtUtc: null,
        appliedAutomationId: null,
      };
      const createdHere = !currentId.current;
      setError(null);
      setSending(true);
      setMessages((current) => [...current, temp]);
      controller.current = new AbortController();

      try {
        const id = await ensureConversation();
        const exchange = await assistantService.sendMessage(
          id,
          content,
          Object.values(extraPaths).map((p) => ({ key: p.key, path: p.path })),
          controller.current.signal,
        );
        const reply = toChat(exchange.assistant);
        // Alvo deduzido agora: as propostas pendentes de antes nasceram como criação e o servidor as deixou substituídas (RN-I15).
        const targetJustSet = !targetRef.current && Boolean(exchange.targetAutomationId);
        setMessages((current) => [
          ...current
            .filter((m) => m.id !== temp.id)
            .map((m) =>
              (reply.proposalState === 'Pending' || targetJustSet) && m.proposalState === 'Pending'
                ? { ...m, proposalState: 'Superseded' as const }
                : m,
            ),
          toChat(exchange.user),
          reply,
        ]);
        // O Claude pode ter deduzido, nesta resposta, a automação que a pessoa quer editar (RN-I15).
        setConversation((current) =>
          current
            ? {
                ...current,
                title: exchange.title,
                targetAutomationId: exchange.targetAutomationId,
                targetAutomationName: exchange.targetAutomationName,
                targetMissing: false,
              }
            : current,
        );
        setPaths(byKey(exchange.paths));
        setServerLimit(exchange.limitReached);
        if (!routeRef.current) setAnnounced(id);
        return true;
      } catch (err) {
        setMessages((current) => current.filter((m) => m.id !== temp.id));
        // Cancelado pela pessoa: a mensagem sai da conversa para poder reescrever.
        if (!controller.current?.signal.aborted) setError(extractApiError(err));
        // Conversa criada só para esse envio e que não gravou nada: não fica vazia no servidor.
        if (createdHere && currentId.current) {
          const orphan = currentId.current;
          if (Object.keys(paths).length === 0) {
            currentId.current = null;
            setConversation(null);
            void assistantService.remove(orphan).catch(() => undefined);
          }
        }
        return false;
      } finally {
        setSending(false);
        controller.current = null;
      }
    },
    // eslint-disable-next-line react-hooks/exhaustive-deps
    [sending, targetAutomationId, paths],
  );

  const cancel = useCallback(() => controller.current?.abort(), []);

  const validatePath = useCallback(
    async (
      key: string,
      path: string,
      expects?: WorkspaceKind,
    ): Promise<{ facts?: PathFacts; error?: string }> => {
      try {
        const id = await ensureConversation();
        const facts = await assistantService.validatePath(id, key, path.trim(), expects);
        setPaths((current) => ({ ...current, [key]: facts }));
        return { facts };
      } catch (err) {
        return { error: extractApiError(err) };
      }
    },
    // eslint-disable-next-line react-hooks/exhaustive-deps
    [targetAutomationId],
  );

  const removePath = useCallback((key: string) => {
    setPaths((current) => {
      const { [key]: _removed, ...rest } = current;
      return rest;
    });
    if (currentId.current)
      void assistantService.removePath(currentId.current, key).catch(() => undefined);
  }, []);

  // Aplicar vale uma vez só (RN-I17): se o servidor recusar porque a proposta já mudou, a tela se alinha com o que está gravado.
  const applyProposal = useMutation(
    useCallback(
      async (messageId: string, newName?: string): Promise<AutomationResponse> => {
        const id = currentId.current;
        if (!id) throw new Error('Sem conversa');
        try {
          const automation = await assistantService.apply(id, messageId, newName);
          setMessages((current) =>
            current.map((m) =>
              m.id === messageId
                ? {
                    ...m,
                    proposalState: 'Applied',
                    appliedAtUtc: new Date().toISOString(),
                    appliedAutomationId: automation.id,
                  }
                : m,
            ),
          );
          setConversation((current) =>
            current && !current.targetAutomationId
              ? {
                  ...current,
                  targetAutomationId: automation.id,
                  targetAutomationName: automation.definition.name,
                  targetMissing: false,
                }
              : current,
          );
          return automation;
        } catch (err) {
          const status = (err as { response?: { status?: number } }).response?.status;
          if (status === 409 && !extractApiError(err).startsWith('Já existe uma automação'))
            void load(id);
          throw err;
        }
      },
      [load],
    ),
  );

  const discardProposal = useCallback(
    async (messageId: string) => {
      if (!currentId.current) return;
      try {
        const updated = await assistantService.discard(currentId.current, messageId);
        setMessages((current) =>
          current.map((m) =>
            m.id === messageId ? { ...m, proposalState: updated.proposalState } : m,
          ),
        );
      } catch (err) {
        setError(extractApiError(err));
        void load(currentId.current);
      }
    },
    [load],
  );

  return {
    conversation,
    conversationId: conversation?.id ?? null,
    announced,
    ackAnnounced: () => setAnnounced(null),
    messages,
    paths,
    loading,
    loadError,
    sending,
    error,
    limitReached,
    lastReply,
    pendingProposal,
    send,
    cancel,
    validatePath,
    removePath,
    applyProposal,
    discardProposal,
    setTitle: (title: string) =>
      setConversation((current) => (current ? { ...current, title } : current)),
    clearError: () => setError(null),
  };
}
