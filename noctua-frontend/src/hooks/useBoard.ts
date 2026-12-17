import { useCallback } from 'react';
import { useOnReconnect, useRealtimeEvent } from '../contexts/RealtimeContext';
import { boardService, type CardPayload } from '../services/board/boardService';
import { useFetch } from './useFetch';
import { useMutation } from './useMutation';

// Um quadro com colunas e cartões; cartões atualizam ao vivo por CardChanged (RN-K09).
export function useBoard(boardId: string | undefined) {
  const board = useFetch(
    () => (boardId ? boardService.getById(boardId) : Promise.resolve(null)),
    [boardId],
  );
  const cards = useFetch(
    () => (boardId ? boardService.getCards(boardId) : Promise.resolve([])),
    [boardId],
  );

  useRealtimeEvent('CardChanged', (event) => {
    if (event.boardId === boardId) cards.refresh();
  });
  useOnReconnect(() => {
    board.refresh();
    cards.refresh();
  });

  return {
    board: board.data,
    cards: cards.data ?? [],
    setCards: cards.setData,
    loading: board.loading || cards.loading,
    error: board.error ?? cards.error,
    reload: useCallback(() => {
      board.reload();
      cards.reload();
    }, [board, cards]),
    refreshBoard: board.refresh,
    refreshCards: cards.refresh,
  };
}

export function useBoardMutations() {
  const create = useMutation(
    useCallback((name: string, columns?: string[]) => boardService.create(name, columns), []),
  );
  const rename = useMutation(
    useCallback((id: string, name: string) => boardService.rename(id, name), []),
  );
  const remove = useMutation(useCallback((id: string) => boardService.remove(id), []));
  const addColumn = useMutation(
    useCallback((id: string, name: string) => boardService.addColumn(id, name), []),
  );
  const renameColumn = useMutation(
    useCallback(
      (id: string, columnId: string, name: string) => boardService.renameColumn(id, columnId, name),
      [],
    ),
  );
  const reorderColumns = useMutation(
    useCallback(
      (id: string, columnIds: string[]) => boardService.reorderColumns(id, columnIds),
      [],
    ),
  );
  const removeColumn = useMutation(
    useCallback(
      (id: string, columnId: string, destinationColumnId?: string) =>
        boardService.removeColumn(id, columnId, destinationColumnId),
      [],
    ),
  );
  const createCard = useMutation(
    useCallback(
      (id: string, columnId: string, payload: CardPayload) =>
        boardService.createCard(id, columnId, payload),
      [],
    ),
  );
  const updateCard = useMutation(
    useCallback(
      (id: string, cardId: string, payload: CardPayload) =>
        boardService.updateCard(id, cardId, payload),
      [],
    ),
  );
  const moveCard = useMutation(
    useCallback(
      (id: string, cardId: string, columnId: string, index: number) =>
        boardService.moveCard(id, cardId, columnId, index),
      [],
    ),
  );
  const archiveCard = useMutation(
    useCallback((id: string, cardId: string) => boardService.archiveCard(id, cardId), []),
  );
  const removeCard = useMutation(
    useCallback((id: string, cardId: string) => boardService.removeCard(id, cardId), []),
  );
  return {
    create,
    rename,
    remove,
    addColumn,
    renameColumn,
    reorderColumns,
    removeColumn,
    createCard,
    updateCard,
    moveCard,
    archiveCard,
    removeCard,
  };
}
