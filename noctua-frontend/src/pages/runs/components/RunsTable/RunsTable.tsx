import { Chip, ClickableRow, Muted, Row, StatusChip, Table } from '../../../../components/common';
import { runStates, triggerKinds } from '../../../../data/runStates';
import type { RunSummaryResponse } from '../../../../types/run';
import { formatDateTime, formatDuration } from '../../../../utils/formatters';

interface RunsTableProps {
  runs: RunSummaryResponse[];
  onOpen: (run: RunSummaryResponse) => void;
}

function duration(run: RunSummaryResponse): string {
  if (!run.startedAtUtc) return '—';
  const end = run.finishedAtUtc ? new Date(run.finishedAtUtc) : new Date();
  return formatDuration(end.getTime() - new Date(run.startedAtUtc).getTime());
}

export function RunsTable({ runs, onOpen }: RunsTableProps) {
  return (
    <Table stack>
      <thead>
        <tr>
          <th>Automação</th>
          <th>Estado</th>
          <th>Gatilho</th>
          <th>Previsto</th>
          <th>Iniciada</th>
          <th>Duração</th>
        </tr>
      </thead>
      <tbody>
        {runs.map((run) => {
          const state = runStates[run.state];
          return (
            <ClickableRow key={run.id} onClick={() => onOpen(run)}>
              <td>
                <strong>{run.automationName}</strong> <Muted>v{run.automationVersion}</Muted>
                {run.reason && (
                  <div>
                    <Muted>{run.reason}</Muted>
                  </div>
                )}
              </td>
              <td>
                <Row $gap={6} $wrap>
                  <StatusChip tone={state.tone} label={state.label} />
                  {run.isTest && <Chip tone="violet">Teste</Chip>}
                  {run.wasDelayed && <Chip tone="warn">Atrasada</Chip>}
                </Row>
              </td>
              <td data-label="Gatilho">{triggerKinds[run.trigger]}</td>
              <td data-label="Previsto">
                <Muted>{formatDateTime(run.scheduledAtUtc)}</Muted>
              </td>
              <td data-label="Iniciada">
                <Muted>{formatDateTime(run.startedAtUtc)}</Muted>
              </td>
              <td data-label="Duração">
                <Muted>{duration(run)}</Muted>
              </td>
            </ClickableRow>
          );
        })}
      </tbody>
    </Table>
  );
}
