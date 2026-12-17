import { forwardRef, type CSSProperties, type HTMLAttributes } from 'react';
import { useSortable } from '@dnd-kit/sortable';
import { CSS } from '@dnd-kit/utilities';
import { Chip, Muted, StatusChip } from '../../../../components/common';
import { taskRunStates } from '../../../../data/taskStates';
import type { CardResponse } from '../../../../services/board/boardService';
import { formatDateTime } from '../../../../utils/formatters';
import { Card, Meta, Title } from './TaskCard.styles';

interface CardViewProps extends HTMLAttributes<HTMLDivElement> {
  card: CardResponse;
  placeholder?: boolean;
  overlay?: boolean;
}

// O corpo do cartão, usado tanto na coluna quanto no clone que flutua durante o arrasto.
export const CardView = forwardRef<HTMLDivElement, CardViewProps>(function CardView(
  { card, placeholder = false, overlay = false, ...rest },
  ref,
) {
  const state = card.runState ? taskRunStates[card.runState] : null;

  return (
    <Card ref={ref} $placeholder={placeholder} $overlay={overlay} {...rest}>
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
});

interface TaskCardProps {
  card: CardResponse;
  onOpen: (card: CardResponse) => void;
}

const TRANSITION = { duration: 240, easing: 'cubic-bezier(0.22, 1, 0.36, 1)' };

export function TaskCard({ card, onOpen }: TaskCardProps) {
  const { attributes, listeners, setNodeRef, transform, transition, isDragging } = useSortable({
    id: card.id,
    transition: TRANSITION,
  });
  const style: CSSProperties = { transform: CSS.Transform.toString(transform), transition };

  return (
    <CardView
      ref={setNodeRef}
      card={card}
      placeholder={isDragging}
      style={style}
      onClick={() => onOpen(card)}
      {...attributes}
      {...listeners}
    />
  );
}
