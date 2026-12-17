import { useSortable } from '@dnd-kit/sortable';
import { CSS } from '@dnd-kit/utilities';
import { GripVertical } from 'lucide-react';
import { Chip, StatusChip } from '../../../../components/common';
import { taskRunStates } from '../../../../data/taskStates';
import type { TodoItemResponse } from '../../../../services/todo/todoService';
import { Handle, Row, Title } from './TodoItemRow.styles';

interface TodoItemRowProps {
  item: TodoItemResponse;
  onToggle: (item: TodoItemResponse) => void;
  onOpen: (item: TodoItemResponse) => void;
}

export function TodoItemRow({ item, onToggle, onOpen }: TodoItemRowProps) {
  const { attributes, listeners, setNodeRef, transform, transition, isDragging } = useSortable({
    id: item.id,
  });
  const done = item.status === 'Completed';
  const state = item.runState ? taskRunStates[item.runState] : null;

  return (
    <Row
      ref={setNodeRef}
      $done={done}
      $dragging={isDragging}
      style={{ transform: CSS.Transform.toString(transform), transition }}
    >
      <Handle aria-label="Arrastar para reordenar" {...attributes} {...listeners}>
        <GripVertical size={14} />
      </Handle>
      <input
        type="checkbox"
        aria-label={`Concluir ${item.title}`}
        checked={done}
        onChange={() => onToggle(item)}
      />
      <Title type="button" $done={done} onClick={() => onOpen(item)}>
        {item.title}
      </Title>
      {state && <StatusChip tone={state.tone} label={state.label} />}
      {item.labels.map((label) => (
        <Chip key={label}>{label}</Chip>
      ))}
    </Row>
  );
}
