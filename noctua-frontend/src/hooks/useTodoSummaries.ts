import { useCallback, useEffect, useMemo, useState } from 'react';
import { useOnReconnect, useRealtimeEvent } from '../contexts/RealtimeContext';
import { todoService, type TodoListResponse } from '../services/todo/todoService';

export interface TodoSummary {
  done: number;
  total: number;
  /** Os primeiros itens pendentes, na ordem da lista: o que vem a seguir. */
  next: string[];
}

// Quantos itens cada lista tem e quantos já foram concluídos, para a coluna de listas mostrar o progresso de todas ao mesmo
// tempo. O resumo é só um complemento: se uma lista não carregar, ela aparece sem contagem. Atualiza ao vivo por TodoItemChanged.
export function useTodoSummaries(lists: TodoListResponse[]) {
  const [summaries, setSummaries] = useState<Record<string, TodoSummary>>({});
  const ids = useMemo(() => lists.map((list) => list.id), [lists]);

  const load = useCallback(async (id: string) => {
    try {
      const items = await todoService.getItems(id);
      const done = items.filter((item) => item.status === 'Completed').length;
      const next = items
        .filter((item) => item.status !== 'Completed')
        .sort((a, b) => a.position - b.position)
        .slice(0, 3)
        .map((item) => item.title);
      setSummaries((current) => ({ ...current, [id]: { done, total: items.length, next } }));
    } catch {
      // Sem resumo para essa lista; a tela continua funcionando.
    }
  }, []);

  useEffect(() => {
    ids.forEach((id) => void load(id));
  }, [ids, load]);

  useRealtimeEvent('TodoItemChanged', (event) => void load(event.todoListId));
  useOnReconnect(() => ids.forEach((id) => void load(id)));

  return summaries;
}
