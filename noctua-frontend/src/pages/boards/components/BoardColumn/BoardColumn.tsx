import { useState, type FormEvent } from 'react';
import { useDroppable } from '@dnd-kit/core';
import { SortableContext, verticalListSortingStrategy } from '@dnd-kit/sortable';
import { ChevronLeft, ChevronRight, Pencil, Plus, Trash2 } from 'lucide-react';
import { Button, Chip } from '../../../../components/common';
import type { CardResponse, ColumnResponse } from '../../../../services/board/boardService';
import { columnDropId } from '../../../../hooks/useKanbanDrag';
import { TaskCard } from '../TaskCard/TaskCard';
import { AddRow, Cards, Column, Head, IconButton } from './BoardColumn.styles';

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
        <IconButton
          type="button"
          aria-label="Mover coluna para a esquerda"
          title="Mover para a esquerda"
          disabled={isFirst}
          onClick={() => onShift(column, -1)}
        >
          <ChevronLeft size={14} />
        </IconButton>
        <IconButton
          type="button"
          aria-label="Mover coluna para a direita"
          title="Mover para a direita"
          disabled={isLast}
          onClick={() => onShift(column, 1)}
        >
          <ChevronRight size={14} />
        </IconButton>
        <IconButton
          type="button"
          aria-label={`Renomear ${column.name}`}
          title="Renomear"
          onClick={() => onRename(column)}
        >
          <Pencil size={13} />
        </IconButton>
        <IconButton
          type="button"
          $danger
          aria-label={`Remover ${column.name}`}
          title="Remover"
          onClick={() => onRemove(column)}
        >
          <Trash2 size={13} />
        </IconButton>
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
