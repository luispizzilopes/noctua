import { useState, type KeyboardEvent } from 'react';
import { X } from 'lucide-react';
import { Field, Hint } from '../Input/Input.styles';
import { Chips, Remove, TagField } from './TagsInput.styles';

interface TagsInputProps {
  label: string;
  tags: string[];
  onChange: (tags: string[]) => void;
  hint?: string;
}

export function TagsInput({ label, tags, onChange, hint }: TagsInputProps) {
  const [text, setText] = useState('');

  function commit() {
    const value = text.trim();
    if (value && !tags.some((tag) => tag.toLowerCase() === value.toLowerCase()))
      onChange([...tags, value]);
    setText('');
  }

  function handleKey(event: KeyboardEvent<HTMLInputElement>) {
    if (event.key === 'Enter' || event.key === ',') {
      event.preventDefault();
      commit();
    } else if (event.key === 'Backspace' && !text && tags.length > 0) {
      onChange(tags.slice(0, -1));
    }
  }

  return (
    <Field as="div">
      {label}
      <TagField>
        {tags.map((tag) => (
          <Chips key={tag}>
            {tag}
            <Remove
              type="button"
              aria-label={`Remover ${tag}`}
              onClick={() => onChange(tags.filter((t) => t !== tag))}
            >
              <X size={12} />
            </Remove>
          </Chips>
        ))}
        <input
          aria-label={label}
          value={text}
          onChange={(event) => setText(event.target.value)}
          onKeyDown={handleKey}
          onBlur={commit}
          placeholder={tags.length ? '' : 'Digite e tecle Enter'}
        />
      </TagField>
      {hint && <Hint>{hint}</Hint>}
    </Field>
  );
}
