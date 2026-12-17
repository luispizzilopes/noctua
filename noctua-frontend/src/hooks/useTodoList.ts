import { useCallback } from 'react';
import { useOnReconnect, useRealtimeEvent } from '../contexts/RealtimeContext';
import { todoService, type TodoItemPayload } from '../services/todo/todoService';
import { useFetch } from './useFetch';
import { useMutation } from './useMutation';

// Itens de uma lista; atualizam ao vivo por TodoItemChanged.
export function useTodoItems(listId: string | undefined) {
  const { data, loading, error, reload, refresh, setData } = useFetch(
    () => (listId ? todoService.getItems(listId) : Promise.resolve([])),
    [listId],
  );

  useRealtimeEvent('TodoItemChanged', (event) => {
    if (event.todoListId === listId) refresh();
  });
  useOnReconnect(refresh);

  return { items: data ?? [], setItems: setData, loading, error, reload, refresh };
}

export function useTodoMutations() {
  const createList = useMutation(useCallback((name: string) => todoService.create(name), []));
  const removeList = useMutation(useCallback((id: string) => todoService.remove(id), []));
  const addItem = useMutation(
    useCallback((id: string, payload: TodoItemPayload) => todoService.addItem(id, payload), []),
  );
  const updateItem = useMutation(
    useCallback(
      (id: string, itemId: string, payload: TodoItemPayload) =>
        todoService.updateItem(id, itemId, payload),
      [],
    ),
  );
  const toggleItem = useMutation(
    useCallback((id: string, itemId: string) => todoService.toggleItem(id, itemId), []),
  );
  const moveItem = useMutation(
    useCallback(
      (id: string, itemId: string, index: number) => todoService.moveItem(id, itemId, index),
      [],
    ),
  );
  const removeItem = useMutation(
    useCallback((id: string, itemId: string) => todoService.removeItem(id, itemId), []),
  );
  return { createList, removeList, addItem, updateItem, toggleItem, moveItem, removeItem };
}
