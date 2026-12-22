import { useId, useMemo, useState, type KeyboardEvent } from 'react';
import { X } from 'lucide-react';
import { canonicalTag } from '../../../utils/folderTree';
import { Field, Hint } from '../Input/Input.styles';
import { Chips, Remove, TagField } from '../TagsInput/TagsInput.styles';
import { Suggestion, Suggestions, Swatch, Wrapper } from './TagPicker.styles';

export interface TagOption {
  name: string;
  color: string | null;
  automationCount?: number;
}

interface TagPickerProps {
  label: string;
  tags: string[];
  // Etiquetas já cadastradas, para o autocomplete e a cor (RN-A19).
  suggestions: TagOption[];
  onChange: (tags: string[]) => void;
  hint?: string;
}

const same = (a: string, b: string) => a.trim().toLowerCase() === b.trim().toLowerCase();

// Etiquetas com autocomplete. Digitar uma grafia equivalente a uma etiqueta existente ("kerdos" → "Kerdos") reaproveita a existente.
export function TagPicker({ label, tags, suggestions, onChange, hint }: TagPickerProps) {
  const listId = useId();
  const [text, setText] = useState('');
  const [open, setOpen] = useState(false);
  const [active, setActive] = useState(0);

  const options = useMemo(() => {
    const needle = text.trim().toLowerCase();
    return suggestions
      .filter((tag) => !tags.some((t) => same(t, tag.name)))
      .filter((tag) => !needle || tag.name.toLowerCase().includes(needle))
      .slice(0, 8);
  }, [suggestions, tags, text]);

  const colorOf = (name: string) => suggestions.find((tag) => same(tag.name, name))?.color ?? null;

  function add(raw: string) {
    const value = canonicalTag(raw, suggestions);
    if (value && !tags.some((tag) => same(tag, value))) onChange([...tags, value]);
    setText('');
    setActive(0);
  }

  function handleKey(event: KeyboardEvent<HTMLInputElement>) {
    if (event.key === 'ArrowDown' && options.length > 0) {
      event.preventDefault();
      setOpen(true);
      setActive((current) => Math.min(options.length - 1, current + 1));
    } else if (event.key === 'ArrowUp' && options.length > 0) {
      event.preventDefault();
      setActive((current) => Math.max(0, current - 1));
    } else if (event.key === 'Enter' || event.key === ',') {
      event.preventDefault();
      // Com o texto vazio não há nada a criar; com texto, a opção marcada só vale se a pessoa navegou até ela.
      add(open && options[active] && text.trim() ? options[active].name : text);
    } else if (event.key === 'Escape') {
      setOpen(false);
    } else if (event.key === 'Backspace' && !text && tags.length > 0) {
      onChange(tags.slice(0, -1));
    }
  }

  return (
    <Field as="div">
      {label}
      <Wrapper>
        <TagField>
          {tags.map((tag) => {
            const color = colorOf(tag);
            return (
              <Chips key={tag} style={color ? { color } : undefined}>
                {tag}
                <Remove
                  type="button"
                  aria-label={`Remover ${tag}`}
                  onClick={() => onChange(tags.filter((t) => t !== tag))}
                >
                  <X size={12} />
                </Remove>
              </Chips>
            );
          })}
          <input
            role="combobox"
            aria-label={label}
            aria-expanded={open && options.length > 0}
            aria-controls={listId}
            aria-autocomplete="list"
            value={text}
            onChange={(event) => {
              setText(event.target.value);
              setOpen(true);
              setActive(0);
            }}
            onFocus={() => setOpen(true)}
            onKeyDown={handleKey}
            onBlur={() => {
              // Deixa o clique numa sugestão acontecer antes de fechar.
              setTimeout(() => setOpen(false), 120);
              if (text.trim()) add(text);
            }}
            placeholder={tags.length ? '' : 'Digite e tecle Enter'}
          />
        </TagField>
        {open && options.length > 0 && (
          <Suggestions id={listId} role="listbox" aria-label="Etiquetas existentes">
            {options.map((option, index) => (
              <Suggestion
                key={option.name}
                role="option"
                aria-selected={index === active}
                $active={index === active}
                onMouseDown={(event) => {
                  event.preventDefault();
                  add(option.name);
                }}
              >
                <Swatch $color={option.color} aria-hidden />
                {option.name}
                {option.automationCount !== undefined && <small>{option.automationCount}</small>}
              </Suggestion>
            ))}
          </Suggestions>
        )}
      </Wrapper>
      {hint && <Hint>{hint}</Hint>}
    </Field>
  );
}
