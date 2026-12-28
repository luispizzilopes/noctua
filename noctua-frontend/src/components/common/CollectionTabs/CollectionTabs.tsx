import { useEffect, useRef, type KeyboardEvent } from 'react';
import { LayoutGrid, Plus, type LucideIcon } from 'lucide-react';
import {
  Count,
  Create,
  Empty,
  Label,
  Meta,
  Name,
  ShowAll,
  Strip,
  Tab,
  Track,
  Wrap,
} from './CollectionTabs.styles';

export interface TabbedItem {
  id: string;
  name: string;
  /** Texto curto ao lado do nome (por exemplo, "3 colunas"). */
  meta?: string;
  /** Progresso do item: aparece como "feitos/total" e como uma linha fina na aba. */
  progress?: { done: number; total: number };
}

interface CollectionTabsProps {
  title: string;
  icon: LucideIcon;
  items: TabbedItem[];
  activeId?: string;
  createLabel: string;
  emptyText: string;
  onSelect: (id: string) => void;
  onCreate: () => void;
  /** Volta à tela com todas as coleções (os cartões). */
  showAllLabel?: string;
  onShowAll?: () => void;
}

// Todas as coleções (listas, quadros) numa faixa acima do conteúdo, que ocupa a largura toda. A atual fica destacada;
// trocar é um clique, ou as setas do teclado.
export function CollectionTabs({
  title,
  icon: Icon,
  items,
  activeId,
  createLabel,
  emptyText,
  onSelect,
  onCreate,
  showAllLabel,
  onShowAll,
}: CollectionTabsProps) {
  const activeRef = useRef<HTMLButtonElement>(null);

  // Com muitas abas, traz a atual para dentro da faixa.
  useEffect(() => {
    activeRef.current?.scrollIntoView?.({ block: 'nearest', inline: 'nearest' });
  }, [activeId, items.length]);

  function handleKey(event: KeyboardEvent, index: number) {
    const step = event.key === 'ArrowRight' ? 1 : event.key === 'ArrowLeft' ? -1 : 0;
    if (step === 0) return;
    const next = items[index + step];
    if (!next) return;
    event.preventDefault();
    onSelect(next.id);
    (event.currentTarget.parentElement?.children[index + step] as HTMLElement | undefined)?.focus();
  }

  return (
    <Wrap aria-label={title}>
      {onShowAll && (
        <ShowAll type="button" onClick={onShowAll}>
          <LayoutGrid size={14} aria-hidden="true" /> <Label>{showAllLabel ?? 'Todos'}</Label>
        </ShowAll>
      )}
      <Strip>
        <Track role="tablist" aria-label={title}>
          {items.length === 0 && <Empty>{emptyText}</Empty>}
          {items.map((item, index) => {
            const active = item.id === activeId;
            const progress = item.progress && item.progress.total > 0 ? item.progress : null;
            return (
              <Tab
                key={item.id}
                ref={active ? activeRef : undefined}
                type="button"
                role="tab"
                aria-selected={active}
                tabIndex={active || (!activeId && index === 0) ? 0 : -1}
                $active={active}
                $percent={progress ? Math.round((progress.done / progress.total) * 100) : null}
                onClick={() => onSelect(item.id)}
                onKeyDown={(event) => handleKey(event, index)}
              >
                <Icon size={15} aria-hidden="true" />
                <Name>{item.name}</Name>
                {progress && (
                  <Count aria-label={`${progress.done} de ${progress.total} concluídas`}>
                    {progress.done}/{progress.total}
                  </Count>
                )}
                {!progress && item.meta && <Meta>{item.meta}</Meta>}
              </Tab>
            );
          })}
        </Track>
      </Strip>
      <Create type="button" onClick={onCreate}>
        <Plus size={14} aria-hidden="true" /> <Label>{createLabel}</Label>
      </Create>
    </Wrap>
  );
}
