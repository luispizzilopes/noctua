import { useSortable } from '@dnd-kit/sortable';
import { CSS } from '@dnd-kit/utilities';
import { CalendarDays, CheckCheck, GripVertical } from 'lucide-react';
import { Chip, StatusChip } from '../../../../components/common';
import { taskRunStates } from '../../../../data/taskStates';
import type { TodoItemResponse } from '../../../../services/todo/todoService';
import { formatDateTime, formatRelative } from '../../../../utils/formatters';
import { Body, Handle, Meta, Row, Title, When } from './TodoItemRow.styles';

interface TodoItemRowProps {
  item: TodoItemResponse;
  onToggle: (item: TodoItemResponse) => void;
  onOpen: (item: TodoItemResponse) => void;
}

function Details({ item, done }: { item: TodoItemResponse; done: boolean }) {
  const state = item.runState ? taskRunStates[item.runState] : null;
  const hasMeta = state || item.labels.length > 0 || item.date || (done && item.completedAtUtc);
  if (!hasMeta) return null;

  return (
    <Meta>
      {done && item.completedAtUtc && (
        <When title={formatDateTime(item.completedAtUtc)}>
          <CheckCheck size={13} aria-hidden="true" />
          concluída {formatRelative(item.completedAtUtc)}
        </When>
      )}
      {state && <StatusChip tone={state.tone} label={state.label} />}
      {item.labels.map((label) => (
        <Chip key={label}>{label}</Chip>
      ))}
      {item.date && (
        <When>
          <CalendarDays size={13} aria-hidden="true" />
          {formatDateTime(item.date)}
        </When>
      )}
    </Meta>
  );
}

// Item a fazer: dá para reordenar arrastando.
export function TodoItemRow({ item, onToggle, onOpen }: TodoItemRowProps) {
  const { attributes, listeners, setNodeRef, transform, transition, isDragging } = useSortable({
    id: item.id,
  });

  return (
    <Row
      ref={setNodeRef}
      $dragging={isDragging}
      style={{ transform: CSS.Transform.toString(transform), transition }}
    >
      <Handle
        data-handle
        aria-label={`Arrastar ${item.title} para reordenar`}
        {...attributes}
        {...listeners}
      >
        <GripVertical size={14} />
      </Handle>
      <input
        type="checkbox"
        aria-label={`Concluir ${item.title}`}
        checked={false}
        onChange={() => onToggle(item)}
      />
      <Body>
        <Title type="button" $done={false} onClick={() => onOpen(item)}>
          {item.title}
        </Title>
        <Details item={item} done={false} />
      </Body>
    </Row>
  );
}

// Item concluído: fica visível, com quando foi feito, e desmarcar o devolve para "a fazer".
export function DoneItemRow({ item, onToggle, onOpen }: TodoItemRowProps) {
  return (
    <Row $dragging={false}>
      <input
        type="checkbox"
        aria-label={`Reabrir ${item.title}`}
        checked
        onChange={() => onToggle(item)}
      />
      <Body>
        <Title type="button" $done onClick={() => onOpen(item)}>
          {item.title}
        </Title>
        <Details item={item} done />
      </Body>
    </Row>
  );
}
