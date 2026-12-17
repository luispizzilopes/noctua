import { act, renderHook } from '@testing-library/react';
import type { DragEndEvent, DragOverEvent, DragStartEvent } from '@dnd-kit/core';
import { useState } from 'react';
import { describe, expect, it, vi } from 'vitest';
import type { CardResponse, ColumnResponse } from '../services/board/boardService';
import { cardsOfColumn } from '../utils/kanban';
import { useKanbanDrag } from './useKanbanDrag';

const card = (id: string, columnId: string, position: number): CardResponse => ({
  id,
  boardId: 'b',
  columnId,
  position,
  title: id,
  summary: null,
  runState: null,
  labels: [],
  date: null,
  artifacts: [],
  runId: null,
  automationId: null,
  movedByUser: false,
  archivedAtUtc: null,
  createdAtUtc: '',
  updatedAtUtc: '',
  recurrences: [],
});

const columns: ColumnResponse[] = [
  { id: 'c1', name: 'A', position: 0 },
  { id: 'c2', name: 'B', position: 1 },
];
const initial = [card('a', 'c1', 1), card('b', 'c1', 2), card('x', 'c2', 1)];

function setup() {
  const onCommit = vi.fn();
  const hook = renderHook(() => {
    const [cards, setCards] = useState(initial);
    return { cards, drag: useKanbanDrag({ cards, columns, setCards, onCommit }) };
  });
  const ids = (column: string) => cardsOfColumn(hook.result.current.cards, column).map((c) => c.id);
  const start = (id: string) =>
    act(() =>
      hook.result.current.drag.onDragStart({ active: { id } } as unknown as DragStartEvent),
    );
  const over = (id: string, overId: string, translatedTop = 0, overTop = 0, overHeight = 40) =>
    act(() =>
      hook.result.current.drag.onDragOver({
        active: { id, rect: { current: { translated: { top: translatedTop } } } },
        over: { id: overId, rect: { top: overTop, height: overHeight } },
      } as unknown as DragOverEvent),
    );
  const end = (id: string, overId: string | null) =>
    act(() =>
      hook.result.current.drag.onDragEnd({
        active: { id },
        over: overId ? { id: overId } : null,
      } as unknown as DragEndEvent),
    );
  return { hook, onCommit, ids, start, over, end };
}

describe('useKanbanDrag', () => {
  it('abre espaço na coluna de destino enquanto arrasta e envia ao soltar', () => {
    const t = setup();
    t.start('a');
    expect(t.hook.result.current.drag.active?.id).toBe('a');

    t.over('a', 'x'); // passou sobre o cartão da outra coluna
    expect(t.ids('c1')).toEqual(['b']);
    expect(t.ids('c2')).toEqual(['a', 'x']);

    // Solto sobre o cartão: a posição final é a dele, como no deslocamento visual da lista ordenável.
    t.end('a', 'x');
    expect(t.onCommit).toHaveBeenCalledWith('a', 'c2', 1);
    expect(t.ids('c2')).toEqual(['x', 'a']);
    expect(t.hook.result.current.drag.active).toBeNull();
  });

  it('entra depois do cartão quando o arrasto passou do meio dele', () => {
    const t = setup();
    t.start('a');
    t.over('a', 'x', 100, 0, 40); // topo arrastado (100) acima do meio (20)? 100 > 20 → depois
    expect(t.ids('c2')).toEqual(['x', 'a']);
  });

  it('solta em coluna vazia no fim da lista', () => {
    const t = setup();
    t.start('x');
    t.over('x', 'col:c1');
    expect(t.ids('c1')).toEqual(['a', 'b', 'x']);
    t.end('x', 'col:c1');
    expect(t.onCommit).toHaveBeenCalledWith('x', 'c1', 2);
  });

  it('reordena na mesma coluna ao soltar sobre outro cartão', () => {
    const t = setup();
    t.start('a');
    t.end('a', 'b');
    expect(t.onCommit).toHaveBeenCalledWith('a', 'c1', 1);
    expect(t.ids('c1')).toEqual(['b', 'a']);
  });

  it('não envia nada quando solta no mesmo lugar', () => {
    const t = setup();
    t.start('a');
    t.end('a', 'a');
    expect(t.onCommit).not.toHaveBeenCalled();
  });

  it('soltar fora ou cancelar devolve o cartão à origem', () => {
    const t = setup();
    t.start('a');
    t.over('a', 'x');
    expect(t.ids('c2')).toContain('a');
    t.end('a', null);
    expect(t.ids('c1')).toEqual(['a', 'b']);
    expect(t.onCommit).not.toHaveBeenCalled();

    t.start('a');
    t.over('a', 'x');
    act(() => t.hook.result.current.drag.onDragCancel());
    expect(t.ids('c1')).toEqual(['a', 'b']);
    expect(t.hook.result.current.drag.active).toBeNull();
  });
});
