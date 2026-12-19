import {
  useLayoutEffect,
  useMemo,
  useRef,
  useState,
  type KeyboardEvent,
  type ChangeEvent,
} from 'react';
import { Check, ChevronDown, ChevronRight, Plus } from 'lucide-react';
import { Button, Muted, Stack } from '../../../../../components/common';
import type { ReturnField } from '../../../../../types/automation';
import { KEY_PATTERN } from '../../../../../utils/flowGraph';
import { mentionedNames, segments, unknownMentions } from '../../../../../utils/fieldMentions';
import type {
  InstructionReference,
  ReferenceGroup,
} from '../../../../../utils/instructionReferences';
import {
  Area,
  Backdrop,
  ChipButton,
  Chips,
  Frame,
  Groups,
  Mark,
  Menu,
  MenuHint,
  MenuItem,
  Mirror,
  Suggestion,
} from './InstructionEditor.styles';
import { MentionChip } from './StepPanel.styles';

const TYPE_LABEL: Record<ReturnField['type'], string> = {
  Text: 'texto',
  Html: 'HTML',
  Number: 'número',
  Boolean: 'sim/não',
  TextList: 'lista de textos',
  ObjectList: 'lista de objetos',
};

const GROUPS: ReferenceGroup[] = ['Variáveis', 'Etapas anteriores', 'Execução'];

// "@" logo antes do cursor (não colado a outra palavra) e "{" ainda aberto.
const AT_TRIGGER = /(?<![\w@./\\-])@([a-z0-9_]*)$/;
const BRACE_TRIGGER = /\{([A-Za-z0-9_.]*)$/;

interface MenuItemData {
  key: string;
  label: string;
  detail: string;
  insert: string;
  /** Campo novo a criar junto com a inserção. */
  create?: string;
}

interface MenuState {
  start: number;
  caret: number;
  items: MenuItemData[];
  hint: string | null;
}

interface InstructionEditorProps {
  value: string;
  onChange: (text: string) => void;
  /** Os campos de retorno que a etapa devolve de fato (os dela ou os do tipo de ação). */
  fields: ReturnField[];
  references: InstructionReference[];
  onCreateField: (name: string) => void;
}

// Instrução com destaque do que tem significado: "@campo" (campo do retorno), "{referência}" e menção sem campo (aviso).
// Digitar "@" sugere os campos do retorno (e permite criar um novo); digitar "{" sugere variáveis e resultados anteriores.
export function InstructionEditor({
  value,
  onChange,
  fields,
  references,
  onCreateField,
}: InstructionEditorProps) {
  const area = useRef<HTMLTextAreaElement>(null);
  const caretMark = useRef<HTMLElement>(null);
  const [focused, setFocused] = useState(false);
  const [menu, setMenu] = useState<MenuState | null>(null);
  const [active, setActive] = useState(0);
  const [place, setPlace] = useState<{ top: number; left: number }>({ top: 0, left: 0 });
  const [ignored, setIgnored] = useState<string[]>([]);
  const [showReferences, setShowReferences] = useState(false);

  const named = useMemo(() => fields.filter((field) => field.name), [fields]);
  const mentioned = useMemo(() => new Set(mentionedNames(value)), [value]);
  const pieces = useMemo(() => segments(value, named), [value, named]);
  const unknown = unknownMentions(value, named).filter((name) => !ignored.includes(name));

  // A caixa cresce com o texto (sem barra de rolagem própria): o destaque por baixo acompanha exatamente.
  useLayoutEffect(() => {
    const element = area.current;
    if (!element) return;
    element.style.height = 'auto';
    element.style.height = `${element.scrollHeight}px`;
  }, [value]);

  // Posição do menu: ao lado do cursor, medida no espelho invisível.
  useLayoutEffect(() => {
    const marker = caretMark.current;
    if (!menu || !marker) return;
    setPlace({ top: marker.offsetTop + 24, left: marker.offsetLeft });
  }, [menu]);

  function detect(text: string, caret: number): MenuState | null {
    const before = text.slice(0, caret);

    const at = AT_TRIGGER.exec(before);
    if (at) {
      const query = at[1];
      const matches = named.filter((field) => field.name.startsWith(query));
      const items: MenuItemData[] = matches.map((field) => ({
        key: `f:${field.name}`,
        label: `@${field.name}`,
        detail: field.description || TYPE_LABEL[field.type],
        insert: `@${field.name}`,
      }));
      const exact = named.some((field) => field.name === query);
      if (query && !exact && KEY_PATTERN.test(query)) {
        items.push({
          key: `c:${query}`,
          label: `Criar campo @${query}`,
          detail: 'adiciona ao retorno desta etapa',
          insert: `@${query}`,
          create: query,
        });
      }
      const hint = items.length
        ? null
        : named.length === 0
          ? 'Esta etapa ainda não tem campos de retorno. Digite o nome do campo para criá-lo.'
          : 'Nenhum campo com esse começo. Continue digitando para criar um novo.';
      return { start: at.index, caret, items, hint };
    }

    const brace = BRACE_TRIGGER.exec(before);
    if (brace) {
      const query = brace[1].toLowerCase();
      const items = references
        .filter((reference) => reference.insert.slice(1, -1).toLowerCase().includes(query))
        .slice(0, 40)
        .map((reference) => ({
          key: reference.insert,
          label: reference.insert,
          detail: reference.detail,
          insert: reference.insert,
        }));
      return {
        start: brace.index,
        caret,
        items,
        hint: items.length ? null : 'Nenhuma referência com esse nome.',
      };
    }

    return null;
  }

  function refresh(text: string, caret: number) {
    const next = detect(text, caret);
    setMenu(next);
    setActive(0);
  }

  function handleChange(event: ChangeEvent<HTMLTextAreaElement>) {
    onChange(event.target.value);
    refresh(event.target.value, event.target.selectionStart);
  }

  function placeCaret(position: number) {
    requestAnimationFrame(() => {
      area.current?.focus();
      area.current?.setSelectionRange(position, position);
    });
  }

  function choose(item: MenuItemData) {
    if (!menu) return;
    const after = value.slice(menu.caret);
    // Espaço depois da menção para seguir digitando; sem ele antes de pontuação ou quebra de linha.
    const needsSpace = after === '' || /^[\w{@]/.test(after);
    const inserted = `${item.insert}${needsSpace ? ' ' : ''}`;
    onChange(value.slice(0, menu.start) + inserted + after);
    if (item.create) onCreateField(item.create);
    setMenu(null);
    placeCaret(menu.start + inserted.length);
  }

  function handleKeyDown(event: KeyboardEvent<HTMLTextAreaElement>) {
    if (!menu || menu.items.length === 0) return;

    if (event.key === 'ArrowDown' || event.key === 'ArrowUp') {
      event.preventDefault();
      const step = event.key === 'ArrowDown' ? 1 : -1;
      setActive((current) => (current + step + menu.items.length) % menu.items.length);
    } else if (event.key === 'Enter' || event.key === 'Tab') {
      event.preventDefault();
      choose(menu.items[active]);
    } else if (event.key === 'Escape') {
      event.preventDefault();
      setMenu(null);
    }
  }

  // Cita um campo ou referência a partir dos chips: no cursor, se a caixa tem foco; senão, no fim do texto.
  function insertText(insert: string) {
    const element = area.current;
    const start =
      element && document.activeElement === element ? element.selectionStart : value.length;
    const end = element && document.activeElement === element ? element.selectionEnd : value.length;
    const before = value.slice(0, start);
    const lead = before === '' || /\s$/.test(before) || /[(["]$/.test(before) ? '' : ' ';
    const next = `${before}${lead}${insert}${value.slice(end)}`;
    onChange(next);
    placeCaret(before.length + lead.length + insert.length);
  }

  const grouped = GROUPS.map((group) => ({
    group,
    items: references.filter((reference) => reference.group === group),
  })).filter((entry) => entry.items.length > 0);

  return (
    <Stack $gap={10}>
      <Frame $focused={focused}>
        <Backdrop aria-hidden="true">
          {pieces.map((piece, index) =>
            piece.kind === 'text' ? (
              piece.text
            ) : (
              <Mark key={index} $kind={piece.kind}>
                {piece.text}
              </Mark>
            ),
          )}
          {'\n'}
        </Backdrop>
        {menu && (
          <Mirror aria-hidden="true">
            {value.slice(0, menu.caret)}
            <i ref={caretMark} />
          </Mirror>
        )}
        <Area
          ref={area}
          aria-label="Instrução"
          value={value}
          spellCheck={false}
          placeholder="Descreva o que a etapa deve fazer. Digite @ para citar um campo do retorno e { para citar variáveis e resultados de etapas anteriores."
          onChange={handleChange}
          onKeyDown={handleKeyDown}
          onKeyUp={(event) => {
            if (['ArrowLeft', 'ArrowRight', 'Home', 'End'].includes(event.key))
              refresh(value, event.currentTarget.selectionStart);
          }}
          onClick={(event) => refresh(value, event.currentTarget.selectionStart)}
          onFocus={() => setFocused(true)}
          onBlur={() => {
            setFocused(false);
            // Deixa o clique no item do menu acontecer antes de fechá-lo.
            window.setTimeout(() => setMenu(null), 120);
          }}
        />
        {menu && (menu.items.length > 0 || menu.hint) && (
          <Menu role="listbox" aria-label="Sugestões" style={{ top: place.top, left: place.left }}>
            {menu.items.map((item, index) => (
              <MenuItem
                key={item.key}
                role="option"
                aria-selected={index === active}
                $active={index === active}
                onMouseEnter={() => setActive(index)}
                onMouseDown={(event) => {
                  event.preventDefault();
                  choose(item);
                }}
              >
                <strong>{item.label}</strong>
                <span>{item.detail}</span>
              </MenuItem>
            ))}
            {menu.items.length === 0 && menu.hint && <MenuHint>{menu.hint}</MenuHint>}
          </Menu>
        )}
      </Frame>

      {unknown.map((name) => (
        <Suggestion key={name} role="status">
          <span>
            A instrução cita <MentionChip>@{name}</MentionChip>, que ainda não é um campo do
            retorno.
          </span>
          <Button size="sm" onClick={() => onCreateField(name)}>
            <Plus size={13} /> Criar campo
          </Button>
          <Button size="sm" onClick={() => setIgnored((current) => [...current, name])}>
            Ignorar
          </Button>
        </Suggestion>
      ))}

      <Stack $gap={6}>
        <Muted>
          {named.length > 0
            ? 'Campos do retorno desta etapa (clique para citar na instrução):'
            : 'Esta etapa não tem campos de retorno. Digite @ na instrução para criar um.'}
        </Muted>
        {named.length > 0 && (
          <Chips>
            {named.map((field) => {
              const used = mentioned.has(field.name);
              return (
                <ChipButton
                  key={field.name}
                  type="button"
                  title={`${TYPE_LABEL[field.type]}${field.description ? ` · ${field.description}` : ''}${used ? ' · já citado' : ' · ainda não citado'}`}
                  onMouseDown={(event) => event.preventDefault()}
                  onClick={() => insertText(`@${field.name}`)}
                >
                  <MentionChip $used={used}>
                    {used && <Check size={11} aria-hidden="true" />}@{field.name}
                  </MentionChip>
                </ChipButton>
              );
            })}
          </Chips>
        )}
      </Stack>

      {references.length > 0 && (
        <Stack $gap={8}>
          <div>
            <Button
              size="sm"
              aria-expanded={showReferences}
              onClick={() => setShowReferences((v) => !v)}
            >
              {showReferences ? <ChevronDown size={13} /> : <ChevronRight size={13} />} Referências
              disponíveis
            </Button>
          </div>
          {showReferences && (
            <Groups>
              {grouped.map(({ group, items }) => (
                <Stack key={group} $gap={6}>
                  <Muted>{group}</Muted>
                  <Chips>
                    {items.map((reference) => (
                      <ChipButton
                        key={reference.insert}
                        type="button"
                        title={reference.detail}
                        onMouseDown={(event) => event.preventDefault()}
                        onClick={() => insertText(reference.insert)}
                      >
                        <MentionChip $used={false}>{reference.insert}</MentionChip>
                      </ChipButton>
                    ))}
                  </Chips>
                </Stack>
              ))}
            </Groups>
          )}
        </Stack>
      )}
    </Stack>
  );
}
