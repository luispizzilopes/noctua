import { CreateTile, OverviewCard, OverviewGrid } from '../../../../components/common';
import type { BoardSummary } from '../../../../hooks/useBoardSummaries';
import type { BoardResponse } from '../../../../services/board/boardService';
import { formatDateTime } from '../../../../utils/formatters';
import { Bars, Lane, LaneHead, Lanes, More } from './BoardsOverview.styles';

interface BoardsOverviewProps {
  boards: BoardResponse[];
  summaries: Record<string, BoardSummary>;
  onOpen: (board: BoardResponse) => void;
  onCreate: () => void;
}

const MAX_LANES = 4;
const MAX_BARS = 5;
// Larguras variadas para os cartinhos parecerem cartões de verdade, sempre as mesmas para o mesmo lugar.
const BAR_WIDTHS = [100, 78, 92, 68, 86];

const plural = (n: number, one: string, many: string) => `${n} ${n === 1 ? one : many}`;

// Cada quadro vira um Kanban em miniatura: as colunas e quantos cartões há em cada uma. Clicar abre o quadro.
export function BoardsOverview({ boards, summaries, onOpen, onCreate }: BoardsOverviewProps) {
  return (
    <OverviewGrid>
      {boards.map((board) => {
        const columns = board.columns ?? [];
        const summary = summaries[board.id];
        const hidden = columns.length - MAX_LANES;
        return (
          <OverviewCard
            key={board.id}
            title={board.name}
            subtitle={[
              plural(columns.length, 'coluna', 'colunas'),
              summary ? plural(summary.total, 'cartão', 'cartões') : null,
            ]
              .filter(Boolean)
              .join(' · ')}
            footer={`Atualizado ${formatDateTime(board.updatedAtUtc)}`}
            onOpen={() => onOpen(board)}
          >
            {columns.length > 0 && (
              <Lanes aria-hidden>
                {columns.slice(0, MAX_LANES).map((column) => {
                  const count = summary?.byColumn[column.id] ?? 0;
                  return (
                    <Lane key={column.id}>
                      <LaneHead $filled={count > 0}>
                        <span>{column.name}</span>
                        {summary && <b>{count}</b>}
                      </LaneHead>
                      <Bars>
                        {Array.from({ length: Math.min(count, MAX_BARS) }, (_, index) => (
                          <i key={index} style={{ width: `${BAR_WIDTHS[index]}%` }} />
                        ))}
                      </Bars>
                      {count > MAX_BARS && <More>+{count - MAX_BARS}</More>}
                    </Lane>
                  );
                })}
                {hidden > 0 && <More>+{hidden}</More>}
              </Lanes>
            )}
          </OverviewCard>
        );
      })}
      <CreateTile label="Novo quadro" onClick={onCreate} />
    </OverviewGrid>
  );
}
