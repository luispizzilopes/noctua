import { Plus, type LucideIcon } from 'lucide-react';
import { Button } from '../Button/Button';
import { ProgressBar } from '../ProgressBar/ProgressBar';
import { Badge, Empty, Head, Item, Items, Line, Meta, Name, Rail } from './CollectionRail.styles';

export { Split } from './CollectionRail.styles';

export interface RailItem {
  id: string;
  name: string;
  /** Texto curto abaixo do nome (por exemplo, "3 colunas"). */
  meta?: string;
  /** Progresso do item: aparece como barra fina e como "feitos/total". */
  progress?: { done: number; total: number };
}

interface CollectionRailProps {
  title: string;
  icon: LucideIcon;
  items: RailItem[];
  activeId?: string;
  createLabel: string;
  emptyText: string;
  onSelect: (id: string) => void;
  onCreate: () => void;
}

// Todas as coleções à vista, com a atual destacada: troca de lista ou de quadro com um clique, sem abrir menu.
export function CollectionRail({
  title,
  icon: Icon,
  items,
  activeId,
  createLabel,
  emptyText,
  onSelect,
  onCreate,
}: CollectionRailProps) {
  return (
    <Rail aria-label={title}>
      <Head>
        <h3>{title}</h3>
        <span>{items.length}</span>
        <Button size="sm" aria-label={createLabel} title={createLabel} onClick={onCreate}>
          <Plus size={14} />
        </Button>
      </Head>
      {items.length === 0 && <Empty>{emptyText}</Empty>}
      <Items>
        {items.map((item) => {
          const active = item.id === activeId;
          return (
            <Item
              key={item.id}
              type="button"
              $active={active}
              aria-current={active ? 'true' : undefined}
              onClick={() => onSelect(item.id)}
            >
              <Line>
                <Icon size={16} aria-hidden="true" />
                <Name $active={active}>{item.name}</Name>
                {item.progress && item.progress.total > 0 && (
                  <Badge>
                    {item.progress.done}/{item.progress.total}
                  </Badge>
                )}
              </Line>
              {item.progress && item.progress.total > 0 && (
                <ProgressBar
                  thin
                  value={item.progress.done}
                  max={item.progress.total}
                  label={`${item.name}: ${item.progress.done} de ${item.progress.total} concluídas`}
                />
              )}
              {item.meta && <Meta>{item.meta}</Meta>}
            </Item>
          );
        })}
      </Items>
    </Rail>
  );
}
