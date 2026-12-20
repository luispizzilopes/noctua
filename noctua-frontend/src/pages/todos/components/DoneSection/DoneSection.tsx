import { useState } from 'react';
import { ChevronDown, ChevronRight } from 'lucide-react';
import type { TodoItemResponse } from '../../../../services/todo/todoService';
import { DoneItemRow } from '../TodoItemRow/TodoItemRow';
import { Items, Section, Toggle } from './DoneSection.styles';

interface DoneSectionProps {
  items: TodoItemResponse[];
  onToggle: (item: TodoItemResponse) => void;
  onOpen: (item: TodoItemResponse) => void;
}

// O que já foi feito continua à vista (as mais recentes primeiro); recolher é opcional.
export function DoneSection({ items, onToggle, onOpen }: DoneSectionProps) {
  const [open, setOpen] = useState(true);
  if (items.length === 0) return null;

  const Chevron = open ? ChevronDown : ChevronRight;
  return (
    <Section aria-label="Concluídas">
      <Toggle type="button" aria-expanded={open} onClick={() => setOpen((current) => !current)}>
        <Chevron size={15} aria-hidden="true" />
        Concluídas <span>{items.length}</span>
      </Toggle>
      {open && (
        <Items>
          {items.map((item) => (
            <DoneItemRow key={item.id} item={item} onToggle={onToggle} onOpen={onOpen} />
          ))}
        </Items>
      )}
    </Section>
  );
}
