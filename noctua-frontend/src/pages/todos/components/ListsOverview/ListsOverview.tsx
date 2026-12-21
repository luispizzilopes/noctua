import { Check, Circle } from 'lucide-react';
import { CreateTile, OverviewCard, OverviewGrid } from '../../../../components/common';
import type { TodoSummary } from '../../../../hooks/useTodoSummaries';
import type { TodoListResponse } from '../../../../services/todo/todoService';
import { formatDateTime } from '../../../../utils/formatters';
import { Empty, Next, Ring } from './ListsOverview.styles';

interface ListsOverviewProps {
  lists: TodoListResponse[];
  summaries: Record<string, TodoSummary>;
  onOpen: (list: TodoListResponse) => void;
  onCreate: () => void;
}

const plural = (n: number, one: string, many: string) => `${n} ${n === 1 ? one : many}`;

const RADIUS = 22;
const LENGTH = 2 * Math.PI * RADIUS;

// Anel com o quanto da lista já foi concluído; verde quando chega a 100%.
function ProgressRing({ done, total }: { done: number; total: number }) {
  const percent = total > 0 ? Math.round((done / total) * 100) : 0;
  return (
    <Ring $complete={total > 0 && done >= total} role="img" aria-label={`${percent}% concluído`}>
      <svg viewBox="0 0 52 52" width="52" height="52" aria-hidden>
        <circle cx="26" cy="26" r={RADIUS} className="track" />
        <circle
          cx="26"
          cy="26"
          r={RADIUS}
          className="value"
          strokeDasharray={LENGTH}
          strokeDashoffset={LENGTH * (1 - percent / 100)}
        />
      </svg>
      <span>{total > 0 ? `${percent}%` : '–'}</span>
    </Ring>
  );
}

// Cada lista mostra o progresso em um anel e as próximas tarefas: dá para saber o que falta sem abrir. Clicar abre a lista.
export function ListsOverview({ lists, summaries, onOpen, onCreate }: ListsOverviewProps) {
  return (
    <OverviewGrid>
      {lists.map((list) => {
        const summary = summaries[list.id];
        const pending = summary ? summary.total - summary.done : 0;
        return (
          <OverviewCard
            key={list.id}
            title={list.name}
            subtitle={
              !summary
                ? undefined
                : summary.total === 0
                  ? 'Nenhuma tarefa'
                  : `${plural(pending, 'pendente', 'pendentes')} · ${plural(summary.done, 'concluída', 'concluídas')}`
            }
            leading={<ProgressRing done={summary?.done ?? 0} total={summary?.total ?? 0} />}
            footer={`Atualizada ${formatDateTime(list.updatedAtUtc)}`}
            onOpen={() => onOpen(list)}
          >
            {summary && summary.total === 0 && (
              <Empty>Abra a lista para adicionar a primeira tarefa.</Empty>
            )}
            {summary && summary.total > 0 && pending === 0 && (
              <Empty $done>
                <Check size={14} aria-hidden /> Tudo concluído
              </Empty>
            )}
            {summary && pending > 0 && (
              <Next>
                {summary.next.map((title, index) => (
                  <li key={index}>
                    <Circle size={13} aria-hidden />
                    <span>{title}</span>
                  </li>
                ))}
                {pending > summary.next.length && (
                  <li className="more">+{pending - summary.next.length} na lista</li>
                )}
              </Next>
            )}
          </OverviewCard>
        );
      })}
      <CreateTile label="Nova lista" onClick={onCreate} />
    </OverviewGrid>
  );
}
