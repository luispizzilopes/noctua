import { describe, expect, it } from 'vitest';
import type { CardResponse } from '../services/board/boardService';
import { cardsOfColumn, dropIndex, indexOverCard, moveCardLocally } from './kanban';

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

const base = [card('a', 'c1', 1), card('b', 'c1', 2), card('c', 'c1', 3), card('x', 'c2', 1)];
const ids = (cards: CardResponse[], column: string) =>
  cardsOfColumn(cards, column).map((c) => c.id);

describe('kanban', () => {
  it('move para outra coluna no meio, entre as vizinhas', () => {
    const next = moveCardLocally(base, 'x', 'c1', 1);
    expect(ids(next, 'c1')).toEqual(['a', 'x', 'b', 'c']);
    expect(ids(next, 'c2')).toEqual([]);
    expect(next.find((c) => c.id === 'x')?.movedByUser).toBe(true);
  });

  it('reordena dentro da mesma coluna', () => {
    expect(ids(moveCardLocally(base, 'a', 'c1', 2), 'c1')).toEqual(['b', 'c', 'a']);
    expect(ids(moveCardLocally(base, 'c', 'c1', 0), 'c1')).toEqual(['c', 'a', 'b']);
  });

  it('move para coluna vazia', () => {
    expect(ids(moveCardLocally(base, 'a', 'c3', 0), 'c3')).toEqual(['a']);
  });

  it('ignora cartão desconhecido', () => {
    expect(moveCardLocally(base, 'zzz', 'c1', 0)).toBe(base);
  });

  it('calcula o índice a partir do cartão sobre o qual foi solto', () => {
    expect(dropIndex(base, 'c1', 'b', 'x')).toBe(1);
    expect(dropIndex(base, 'c1', null, 'x')).toBe(3);
    expect(dropIndex(base, 'c1', 'b', 'a')).toBe(0); // 'a' sai da lista antes de contar
  });

  it('calcula o índice ao passar sobre um cartão, antes ou depois do meio', () => {
    expect(indexOverCard(base, 'b', 'x', false)).toBe(1);
    expect(indexOverCard(base, 'b', 'x', true)).toBe(2);
    // o próprio cartão arrastado sai da conta
    expect(indexOverCard(base, 'c', 'a', false)).toBe(1);
    expect(indexOverCard(base, 'zzz', 'a', false)).toBe(0);
  });
});
