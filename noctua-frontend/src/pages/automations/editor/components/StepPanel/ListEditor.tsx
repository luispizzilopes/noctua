import { useState, type KeyboardEvent } from 'react';
import { Plus, Trash2 } from 'lucide-react';
import { Button, Input, Muted, Row, Stack } from '../../../../../components/common';

interface ListEditorProps {
  label: string;
  items: string[];
  placeholder?: string;
  hint?: string;
  onChange: (items: string[]) => void;
}

export function ListEditor({ label, items, placeholder, hint, onChange }: ListEditorProps) {
  const [text, setText] = useState('');

  function add() {
    const value = text.trim();
    if (value && !items.includes(value)) onChange([...items, value]);
    setText('');
  }

  function handleKey(event: KeyboardEvent<HTMLInputElement>) {
    if (event.key === 'Enter') {
      event.preventDefault();
      add();
    }
  }

  return (
    <Stack $gap={6}>
      <Row>
        <Input
          aria-label={label}
          label={label}
          value={text}
          placeholder={placeholder}
          onChange={(e) => setText(e.target.value)}
          onKeyDown={handleKey}
        />
        <Button
          size="sm"
          aria-label={`Adicionar em ${label}`}
          disabled={!text.trim()}
          onClick={add}
        >
          <Plus size={14} />
        </Button>
      </Row>
      {hint && <Muted>{hint}</Muted>}
      {items.map((item) => (
        <Row key={item}>
          <code>{item}</code>
          <Button
            size="sm"
            variant="danger"
            aria-label={`Remover ${item}`}
            onClick={() => onChange(items.filter((i) => i !== item))}
          >
            <Trash2 size={13} />
          </Button>
        </Row>
      ))}
    </Stack>
  );
}
