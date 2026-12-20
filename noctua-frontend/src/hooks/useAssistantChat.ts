import { useCallback, useMemo, useRef, useState } from 'react';
import {
  ASSISTANT_MAX_CHARS,
  ASSISTANT_MAX_MESSAGES,
  assistantService,
  type AssistantMessagePayload,
  type AssistantReply,
  type PathFacts,
} from '../services/assistant/assistantService';
import type { WorkspaceKind } from '../types/automation';
import { extractApiError } from '../utils/apiError';

export interface ChatMessage {
  id: number;
  role: 'user' | 'assistant';
  text: string;
  reply?: AssistantReply;
}

const toPayload = (messages: ChatMessage[]): AssistantMessagePayload[] =>
  messages.map((message) => ({
    role: message.role === 'user' ? 'User' : 'Assistant',
    content: message.text,
  }));

// Estado da conversa com o assistente: só em memória da tela (nada é salvo). Mantém os caminhos já validados,
// que acompanham cada turno porque o servidor os valida de novo (RN-I01, RN-I04).
export function useAssistantChat(automationId?: string) {
  const [messages, setMessages] = useState<ChatMessage[]>([]);
  const [paths, setPaths] = useState<Record<string, PathFacts>>({});
  const [sending, setSending] = useState(false);
  const [error, setError] = useState<string | null>(null);
  const controller = useRef<AbortController | null>(null);
  const nextId = useRef(1);

  const totalChars = useMemo(
    () => messages.reduce((sum, message) => sum + message.text.length, 0),
    [messages],
  );
  const limitReached =
    messages.length >= ASSISTANT_MAX_MESSAGES - 1 || totalChars >= ASSISTANT_MAX_CHARS - 500;

  const lastReply = useMemo(() => {
    const last = messages[messages.length - 1];
    return last?.role === 'assistant' ? (last.reply ?? null) : null;
  }, [messages]);

  const send = useCallback(
    async (text: string, extraPaths: Record<string, PathFacts> = {}): Promise<boolean> => {
      const content = text.trim();
      if (!content || sending) return false;

      const user: ChatMessage = { id: nextId.current++, role: 'user', text: content };
      const history = [...messages, user];
      const allPaths = { ...paths, ...extraPaths };
      setMessages(history);
      setError(null);
      setSending(true);
      controller.current = new AbortController();

      try {
        const reply = await assistantService.sendMessage(
          toPayload(history),
          Object.values(allPaths).map((p) => ({ key: p.key, path: p.path })),
          controller.current.signal,
          automationId,
        );
        setMessages([
          ...history,
          { id: nextId.current++, role: 'assistant', text: reply.message, reply },
        ]);
        return true;
      } catch (err) {
        // Cancelado pela pessoa: a mensagem dela sai da conversa para poder reescrever.
        if (controller.current?.signal.aborted) {
          setMessages(messages);
        } else {
          setError(extractApiError(err));
        }
        return false;
      } finally {
        setSending(false);
        controller.current = null;
      }
    },
    [messages, paths, sending, automationId],
  );

  const cancel = useCallback(() => controller.current?.abort(), []);

  const validatePath = useCallback(
    async (
      key: string,
      path: string,
      expects?: WorkspaceKind,
    ): Promise<{ facts?: PathFacts; error?: string }> => {
      try {
        const facts = await assistantService.validatePath(key, path.trim(), expects);
        setPaths((current) => ({ ...current, [key]: facts }));
        return { facts };
      } catch (err) {
        return { error: extractApiError(err) };
      }
    },
    [],
  );

  const removePath = useCallback((key: string) => {
    setPaths((current) => {
      const { [key]: _removed, ...rest } = current;
      return rest;
    });
  }, []);

  const reset = useCallback(() => {
    controller.current?.abort();
    setMessages([]);
    setPaths({});
    setError(null);
    setSending(false);
  }, []);

  return {
    messages,
    paths,
    sending,
    error,
    limitReached,
    lastReply,
    send,
    cancel,
    validatePath,
    removePath,
    reset,
    clearError: () => setError(null),
  };
}
