import {
  useCallback,
  useEffect,
  useId,
  useLayoutEffect,
  useMemo,
  useRef,
  useState,
  type KeyboardEvent,
} from 'react';
import { createPortal } from 'react-dom';
import { Check, ChevronDown } from 'lucide-react';
import { Empty, Field, Hint, Label, Menu, Option, Placeholder, Trigger } from './Select.styles';

export interface SelectOption {
  value: string;
  label: string;
}

interface SelectProps {
  label?: string;
  error?: string | null;
  options: SelectOption[];
  value: string;
  // Mesma forma do onChange de um <select>, para os pontos de uso não mudarem.
  onChange: (event: { target: { value: string } }) => void;
  disabled?: boolean;
  placeholder?: string;
  'aria-label'?: string;
}

interface Placement {
  top: number;
  left: number;
  width: number;
  up: boolean;
}

const MENU_MAX = 288;
const GAP = 4;

// Dropdown próprio (lista com busca por letra, teclado e posicionamento que vira para cima quando falta espaço).
export function Select({
  label,
  error,
  options,
  value,
  onChange,
  disabled,
  placeholder = 'Selecionar',
  ...rest
}: SelectProps) {
  const id = useId();
  const trigger = useRef<HTMLButtonElement>(null);
  const menu = useRef<HTMLUListElement>(null);
  const typed = useRef({ text: '', at: 0 });
  const [open, setOpen] = useState(false);
  const [active, setActive] = useState(0);
  const [place, setPlace] = useState<Placement | null>(null);

  const selectedIndex = useMemo(
    () => options.findIndex((option) => option.value === value),
    [options, value],
  );
  const selected = selectedIndex >= 0 ? options[selectedIndex] : null;

  const measure = useCallback(() => {
    const rect = trigger.current?.getBoundingClientRect();
    if (!rect) return;
    const below = window.innerHeight - rect.bottom - GAP;
    const above = rect.top - GAP;
    const up = below < Math.min(MENU_MAX, options.length * 32 + 8) && above > below;
    setPlace({
      left: rect.left,
      width: rect.width,
      up,
      top: up ? rect.top - GAP : rect.bottom + GAP,
    });
  }, [options.length]);

  const close = useCallback(() => setOpen(false), []);

  const choose = useCallback(
    (index: number) => {
      const option = options[index];
      if (option) onChange({ target: { value: option.value } });
      setOpen(false);
      trigger.current?.focus();
    },
    [options, onChange],
  );

  function openMenu() {
    if (disabled) return;
    setActive(selectedIndex >= 0 ? selectedIndex : 0);
    measure();
    setOpen(true);
  }

  useLayoutEffect(() => {
    if (!open || !place) return;
    // Mantém a opção ativa à vista e, quando abre para cima, encosta o menu no botão.
    const node = menu.current;
    if (!node) return;
    if (place.up) node.style.top = `${place.top - node.offsetHeight}px`;
    const item = node.children[active] as HTMLElement | undefined;
    item?.scrollIntoView({ block: 'nearest' });
  }, [open, place, active]);

  useEffect(() => {
    if (!open) return;
    const onPointer = (event: MouseEvent) => {
      const target = event.target as Node;
      if (!trigger.current?.contains(target) && !menu.current?.contains(target)) close();
    };
    const onViewport = (event: Event) => {
      if (event.type === 'scroll' && menu.current?.contains(event.target as Node)) return;
      measure();
    };
    document.addEventListener('mousedown', onPointer);
    window.addEventListener('resize', onViewport);
    window.addEventListener('scroll', onViewport, true);
    return () => {
      document.removeEventListener('mousedown', onPointer);
      window.removeEventListener('resize', onViewport);
      window.removeEventListener('scroll', onViewport, true);
    };
  }, [open, measure, close]);

  function handleKey(event: KeyboardEvent<HTMLButtonElement>) {
    if (disabled) return;
    const last = options.length - 1;

    if (!open) {
      if (['ArrowDown', 'ArrowUp', 'Enter', ' '].includes(event.key)) {
        event.preventDefault();
        openMenu();
      }
      return;
    }

    switch (event.key) {
      case 'Escape':
        // Fecha só o dropdown; sem isto o Escape também fecharia o modal em volta.
        event.preventDefault();
        event.stopPropagation();
        close();
        return;
      case 'ArrowDown':
        event.preventDefault();
        setActive((current) => Math.min(last, current + 1));
        return;
      case 'ArrowUp':
        event.preventDefault();
        setActive((current) => Math.max(0, current - 1));
        return;
      case 'Home':
        event.preventDefault();
        setActive(0);
        return;
      case 'End':
        event.preventDefault();
        setActive(last);
        return;
      case 'Enter':
      case ' ':
        event.preventDefault();
        choose(active);
        return;
      case 'Tab':
        close();
        return;
    }

    // Digitar letras salta para a opção que começa com elas.
    if (event.key.length === 1 && !event.metaKey && !event.ctrlKey) {
      const now = Date.now();
      typed.current.text =
        now - typed.current.at > 600 ? event.key : typed.current.text + event.key;
      typed.current.at = now;
      const needle = typed.current.text.toLowerCase();
      const found = options.findIndex((option) => option.label.toLowerCase().startsWith(needle));
      if (found >= 0) setActive(found);
    }
  }

  const listId = `${id}-list`;

  return (
    <Field>
      {label && <Label id={`${id}-label`}>{label}</Label>}
      <Trigger
        ref={trigger}
        type="button"
        role="combobox"
        aria-haspopup="listbox"
        aria-expanded={open}
        aria-controls={open ? listId : undefined}
        aria-activedescendant={open ? `${id}-opt-${active}` : undefined}
        aria-labelledby={label ? `${id}-label` : undefined}
        aria-label={label ? undefined : rest['aria-label']}
        disabled={disabled}
        $invalid={Boolean(error)}
        $open={open}
        onClick={() => (open ? close() : openMenu())}
        onKeyDown={handleKey}
      >
        {selected ? <span>{selected.label}</span> : <Placeholder>{placeholder}</Placeholder>}
        <ChevronDown size={16} aria-hidden="true" />
      </Trigger>
      {error && <Hint $error>{error}</Hint>}
      {open &&
        place &&
        createPortal(
          <Menu
            ref={menu}
            id={listId}
            role="listbox"
            $up={place.up}
            style={{
              left: place.left,
              top: place.up ? undefined : place.top,
              minWidth: place.width,
            }}
          >
            {options.length === 0 && <Empty>Nenhuma opção</Empty>}
            {options.map((option, index) => (
              <Option
                key={option.value}
                id={`${id}-opt-${index}`}
                role="option"
                aria-selected={option.value === value}
                $active={index === active}
                $selected={option.value === value}
                onMouseEnter={() => setActive(index)}
                onMouseDown={(event) => event.preventDefault()}
                onClick={() => choose(index)}
              >
                <span>{option.label}</span>
                {option.value === value && <Check size={14} aria-hidden="true" />}
              </Option>
            ))}
          </Menu>,
          document.body,
        )}
    </Field>
  );
}
