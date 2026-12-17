import { useSortable } from '@dnd-kit/sortable';
import { CSS } from '@dnd-kit/utilities';
import { Chip, Muted, StatusChip } from '../../../../components/common';
import { taskRunStates } from '../../../../data/taskStates';
import type { CardResponse } from '../../../../services/board/boardService';
import { formatDateTime } from '../../../../utils/formatters';
import { Card, Meta, Title } from './TaskCard.styles';

interface TaskCardProps {
  card: CardResponse;
  onOpen: (card: CardResponse) => void;
}

export function TaskCard({ card, onOpen }: TaskCardProps) {
  const { attributes, listeners, setNodeRef, transform, transition, isDragging } = useSortable({
    id: card.id,
  });
  const state = card.runState ? taskRunStates[card.runState] : null;

  return (
    <Card
      ref={setNodeRef}
      $dragging={isDragging}
      style={{ transform: CSS.Transform.toString(transform), transition }}
      onClick={() => onOpen(card)}
      {...attributes}
      {...listeners}
    >
      <Title>{card.title}</Title>
      {card.summary && (
        <Muted>{card.summary.length > 120 ? `${card.summary.slice(0, 120)}…` : card.summary}</Muted>
      )}
      <Meta>
        {state && <StatusChip tone={state.tone} label={state.label} />}
        {card.labels.map((label) => (
          <Chip key={label}>{label}</Chip>
        ))}
        {card.artifacts.length > 0 && <Chip tone="info">{card.artifacts.length} artefato(s)</Chip>}
        {card.recurrences.length > 0 && <Chip tone="violet">+{card.recurrences.length}</Chip>}
      </Meta>
      {card.date && <Muted>{formatDateTime(card.date)}</Muted>}
    </Card>
  );
}
