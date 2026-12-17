import type { CardResponse } from '../services/board/boardService';

// Cartões de uma coluna na ordem de exibição (posição fracionária, como no backend).
export function cardsOfColumn(cards: CardResponse[], columnId: string): CardResponse[] {
  return cards.filter((card) => card.columnId === columnId).sort((a, b) => a.position - b.position);
}

// Move um cartão para `index` dentro de `columnId` já na tela (atualização otimista). A posição nova fica
// entre as vizinhas, sem renumerar a coluna inteira; o servidor devolve a posição definitiva.
export function moveCardLocally(
  cards: CardResponse[],
  cardId: string,
  columnId: string,
  index: number,
): CardResponse[] {
  const moving = cards.find((card) => card.id === cardId);
  if (!moving) return cards;

  const target = cardsOfColumn(cards, columnId).filter((card) => card.id !== cardId);
  const at = Math.max(0, Math.min(index, target.length));
  const before = target[at - 1]?.position;
  const after = target[at]?.position;

  let position: number;
  if (before === undefined && after === undefined) position = 1;
  else if (before === undefined) position = (after as number) - 1;
  else if (after === undefined) position = before + 1;
  else position = (before + after) / 2;

  return cards.map((card) =>
    card.id === cardId ? { ...card, columnId, position, movedByUser: true } : card,
  );
}

// Posição em que o cartão cairia, a partir do cartão sobre o qual foi solto (ou o fim da coluna).
export function dropIndex(
  cards: CardResponse[],
  columnId: string,
  overCardId: string | null,
  movingId: string,
): number {
  const column = cardsOfColumn(cards, columnId).filter((card) => card.id !== movingId);
  if (!overCardId) return column.length;
  const index = column.findIndex((card) => card.id === overCardId);
  return index < 0 ? column.length : index;
}

// Índice de inserção ao passar sobre um cartão: antes dele, ou depois quando o cartão arrastado já passou do meio.
export function indexOverCard(
  cards: CardResponse[],
  overCardId: string,
  movingId: string,
  pastMiddle: boolean,
): number {
  const over = cards.find((card) => card.id === overCardId);
  if (!over) return 0;
  const column = cardsOfColumn(cards, over.columnId).filter((card) => card.id !== movingId);
  const at = column.findIndex((card) => card.id === overCardId);
  return Math.max(0, at) + (pastMiddle ? 1 : 0);
}
