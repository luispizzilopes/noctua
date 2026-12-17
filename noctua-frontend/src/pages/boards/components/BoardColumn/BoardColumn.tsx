import { useState, type FormEvent } from 'react';
import { useDroppable } from '@dnd-kit/core';
import { SortableContext, verticalListSortingStrategy } from '@dnd-kit/sortable';
import { ChevronLeft, ChevronRight, Pencil, Plus, Trash2 } from 'lucide-react';
import { Button, Chip } from '../../../../components/common';
import type { CardResponse, ColumnResponse } from '../../../../services/board/boardService';
import { TaskCard } from '../TaskCard/TaskCard';
import { AddRow, Cards, Column, Head } from './BoardColumn.styles';

interface BoardColumnProps {
  column: ColumnResponse;
  cards: CardResponse[];
  isFirst: boolean;
  isLast: boolean;
  onOpenCard: (card: CardResponse) => void;
  onAddCard: (columnId: string, title: string) => void;
  onRename: (column: ColumnResponse) => void;
  onRemove: (column: ColumnResponse) => void;
  onShift: (column: ColumnResponse, direction: -1 | 1) => void;
}

export const columnDropId = (columnId: string) => `col:${columnId}`;

export function BoardColumn({
  column,
  cards,
  isFirst,
  isLast,
  onOpenCard,
  onAddCard,
  onRename,
  onRemove,
  onShift,
}: BoardColumnProps) {
  const { setNodeRef, isOver } = useDroppable({ id: columnDropId(column.id) });
  const [title, setTitle] = useState('');

  function handleSubmit(event: FormEvent) {
    event.preventDefault();
    if (!title.trim()) return;
    onAddCard(column.id, title.trim());
    setTitle('');
  }

  return (
    <Column ref={setNodeRef} $over={isOver} aria-label={`Coluna ${column.name}`}>
      <Head>
        <h3>{column.name}</h3>
        <Chip>{cards.length}</Chip>
        <Button
          size="sm"
          aria-label="Mover coluna para a esquerda"
          disabled={isFirst}
          onClick={() => onShift(column, -1)}
        >
          <ChevronLeft size={13} />
        </Button>
        <Button
          size="sm"
          aria-label="Mover coluna para a direita"
          disabled={isLast}
          onClick={() => onShift(column, 1)}
        >
          <ChevronRight size={13} />
        </Button>
        <Button size="sm" aria-label={`Renomear ${column.name}`} onClick={() => onRename(column)}>
          <Pencil size={13} />
        </Button>
        <Button
          size="sm"
          variant="danger"
          aria-label={`Remover ${column.name}`}
          onClick={() => onRemove(column)}
        >
          <Trash2 size={13} />
        </Button>
      </Head>
      <SortableContext items={cards.map((card) => card.id)} strategy={verticalListSortingStrategy}>
        <Cards>
          {cards.map((card) => (
            <TaskCard key={card.id} card={card} onOpen={onOpenCard} />
          ))}
        </Cards>
      </SortableContext>
      <AddRow onSubmit={handleSubmit}>
        <input
          aria-label={`Novo cartão em ${column.name}`}
          placeholder="Novo cartão"
          value={title}
          onChange={(event) => setTitle(event.target.value)}
        />
        <Button type="submit" size="sm" aria-label="Adicionar cartão" disabled={!title.trim()}>
          <Plus size={13} />
        </Button>
      </AddRow>
    </Column>
  );
}
