import { useCallback, useRef, useState } from 'react';
import {
  MouseSensor,
  TouchSensor,
  closestCorners,
  pointerWithin,
  useSensor,
  useSensors,
  type CollisionDetection,
  type DragEndEvent,
  type DragOverEvent,
  type DragStartEvent,
} from '@dnd-kit/core';
import type { CardResponse, ColumnResponse } from '../services/board/boardService';
import { cardsOfColumn, indexOverCard, moveCardLocally } from '../utils/kanban';

export const columnDropId = (columnId: string) => `col:${columnId}`;
const isColumnId = (id: string) => id.startsWith('col:');

// Prefere o cartão sob o ponteiro (para abrir espaço entre cartões); sem cartão, a coluna; sem nada, o mais próximo.
const collisionDetection: CollisionDetection = (args) => {
  const hits = pointerWithin(args);
  if (hits.length > 0) {
    const card = hits.find((hit) => !isColumnId(String(hit.id)));
    return card ? [card] : hits;
  }
  return closestCorners(args);
};

interface Options {
  cards: CardResponse[];
  columns: ColumnResponse[];
  setCards: (cards: CardResponse[]) => void;
  onCommit: (cardId: string, columnId: string, index: number) => void;
}

// Arrastar e soltar do quadro: o cartão muda de coluna enquanto é arrastado (a coluna de destino abre espaço),
// um clone flutua sob o cursor, e só ao soltar a posição é enviada ao servidor. Esc ou soltar fora desfaz.
export function useKanbanDrag({ cards, columns, setCards, onCommit }: Options) {
  // No mouse, arrastar 6px já move o cartão; no toque é preciso segurar, senão não daria para rolar o quadro.
  const sensors = useSensors(
    useSensor(MouseSensor, { activationConstraint: { distance: 6 } }),
    useSensor(TouchSensor, { activationConstraint: { delay: 220, tolerance: 8 } }),
  );
  const [active, setActive] = useState<CardResponse | null>(null);
  const snapshot = useRef<CardResponse[] | null>(null);

  const reset = useCallback(() => {
    snapshot.current = null;
    setActive(null);
  }, []);

  const columnOf = useCallback(
    (overId: string): string | null => {
      if (isColumnId(overId)) {
        const id = overId.slice(4);
        return columns.some((column) => column.id === id) ? id : null;
      }
      return cards.find((card) => card.id === overId)?.columnId ?? null;
    },
    [cards, columns],
  );

  const onDragStart = useCallback(
    (event: DragStartEvent) => {
      snapshot.current = cards;
      setActive(cards.find((card) => card.id === event.active.id) ?? null);
    },
    [cards],
  );

  const onDragOver = useCallback(
    (event: DragOverEvent) => {
      const { active: dragged, over } = event;
      if (!over) return;
      const movingId = String(dragged.id);
      const overId = String(over.id);
      const moving = cards.find((card) => card.id === movingId);
      const targetColumn = columnOf(overId);
      if (!moving || !targetColumn || moving.columnId === targetColumn) return;

      // Mudou de coluna: o cartão entra na nova coluna já na posição sob o ponteiro.
      let index: number;
      if (isColumnId(overId)) {
        index = cardsOfColumn(cards, targetColumn).length;
      } else {
        const translated = dragged.rect.current.translated;
        const pastMiddle = translated
          ? translated.top > over.rect.top + over.rect.height / 2
          : false;
        index = indexOverCard(cards, overId, movingId, pastMiddle);
      }
      setCards(moveCardLocally(cards, movingId, targetColumn, index));
    },
    [cards, columnOf, setCards],
  );

  const onDragEnd = useCallback(
    (event: DragEndEvent) => {
      const { active: dragged, over } = event;
      const movingId = String(dragged.id);
      const moving = cards.find((card) => card.id === movingId);
      const original = snapshot.current;
      reset();
      if (!moving) return;

      if (!over) {
        if (original) setCards(original);
        return;
      }

      const overId = String(over.id);
      const column = columnOf(overId) ?? moving.columnId;
      const list = cardsOfColumn(cards, column);
      let index = list.findIndex((card) => card.id === movingId);

      // Mesma coluna: a posição final é a do cartão sobre o qual foi solto.
      if (!isColumnId(overId) && overId !== movingId) {
        const overIndex = list.findIndex((card) => card.id === overId);
        if (overIndex >= 0) index = overIndex;
      } else if (isColumnId(overId)) {
        index = list.length - 1;
      }

      const next = moveCardLocally(cards, movingId, column, Math.max(0, index));
      setCards(next);

      const before = original?.find((card) => card.id === movingId);
      const unchanged =
        before &&
        before.columnId === column &&
        cardsOfColumn(original ?? [], column).findIndex((c) => c.id === movingId) === index;
      if (!unchanged) onCommit(movingId, column, Math.max(0, index));
    },
    [cards, columnOf, onCommit, reset, setCards],
  );

  const onDragCancel = useCallback(() => {
    if (snapshot.current) setCards(snapshot.current);
    reset();
  }, [reset, setCards]);

  return { sensors, collisionDetection, active, onDragStart, onDragOver, onDragEnd, onDragCancel };
}
