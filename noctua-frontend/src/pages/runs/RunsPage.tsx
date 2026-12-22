import { useState } from 'react';
import { useNavigate, useParams } from 'react-router-dom';
import {
  Card,
  Chip,
  EmptyState,
  FormError,
  Input,
  Loading,
  Muted,
  PageHeader,
  Select,
  Button,
} from '../../components/common';
import { runStates } from '../../data/runStates';
import { useInstance } from '../../contexts/InstanceContext';
import { useAutomations } from '../../hooks/useAutomations';
import { useFolders } from '../../hooks/useOrganization';
import { useRuns } from '../../hooks/useRuns';
import type { RunState } from '../../types/run';
import { flattenFolders } from '../../utils/folderTree';
import { RunDetail } from './components/RunDetail/RunDetail';
import { RunsTable } from './components/RunsTable/RunsTable';
import { Filters, Pager, QueueBar } from './RunsPage.styles';

const STATE_OPTIONS = [
  { value: '', label: 'Todos os estados' },
  ...(Object.keys(runStates) as RunState[]).map((value) => ({
    value,
    label: runStates[value].label,
  })),
];

// Dia inteiro: do início do dia local de `from` até o fim do dia local de `to`.
const startOfDay = (value: string) =>
  value ? new Date(`${value}T00:00:00`).toISOString() : undefined;
const endOfDay = (value: string) =>
  value ? new Date(`${value}T23:59:59.999`).toISOString() : undefined;

export function RunsPage() {
  const { id } = useParams();
  if (id) return <RunDetail runId={id} />;
  return <RunsList />;
}

function RunsList() {
  const navigate = useNavigate();
  const { queue } = useInstance();
  const { automations } = useAutomations({});
  const { folders } = useFolders();
  const [automationId, setAutomationId] = useState('');
  const [state, setState] = useState<RunState | ''>('');
  const [from, setFrom] = useState('');
  const [to, setTo] = useState('');
  const [tag, setTag] = useState('');
  const [folderId, setFolderId] = useState('');
  const [page, setPage] = useState(1);

  const { runs, totalCount, totalPages, loading, error } = useRuns(
    {
      automationId: automationId || undefined,
      state: state || undefined,
      from: startOfDay(from),
      to: endOfDay(to),
      tag: tag.trim() || undefined,
      // Com subpastas (RN-A22): a pasta escolhida e tudo o que há dentro dela.
      folderId: folderId || undefined,
    },
    page,
  );

  const filtered = Boolean(automationId || state || from || to || tag.trim() || folderId);
  const change =
    <T,>(set: (value: T) => void) =>
    (value: T) => {
      set(value);
      setPage(1);
    };

  return (
    <>
      <PageHeader title="Execuções" subtitle="Histórico completo, atualizado em tempo real" />
      {queue && (
        <QueueBar>
          <Chip tone={queue.running > 0 ? 'info' : 'muted'}>{queue.running} rodando</Chip>
          <Chip tone={queue.queued > 0 ? 'warn' : 'muted'}>{queue.queued} na fila</Chip>
          {queue.waiting > 0 && <Chip>{queue.waiting} aguardando</Chip>}
          <Muted>Limite de {queue.maxConcurrentRuns} simultâneas</Muted>
        </QueueBar>
      )}
      <Filters>
        <Select
          aria-label="Automação"
          value={automationId}
          onChange={(event) => change(setAutomationId)(event.target.value)}
          options={[
            { value: '', label: 'Todas as automações' },
            ...automations.map((a) => ({ value: a.id, label: a.name })),
          ]}
        />
        <Select
          aria-label="Pasta"
          value={folderId}
          onChange={(event) => change(setFolderId)(event.target.value)}
          options={[
            { value: '', label: 'Todas as pastas' },
            ...flattenFolders(folders).map(({ node, label }) => ({ value: node.id, label })),
          ]}
        />
        <Select
          aria-label="Estado"
          value={state}
          onChange={(event) => change(setState)(event.target.value as RunState | '')}
          options={STATE_OPTIONS}
        />
        <Input
          aria-label="De"
          type="date"
          value={from}
          onChange={(event) => change(setFrom)(event.target.value)}
        />
        <Input
          aria-label="Até"
          type="date"
          value={to}
          onChange={(event) => change(setTo)(event.target.value)}
        />
        <Input
          aria-label="Etiqueta"
          placeholder="Etiqueta"
          value={tag}
          onChange={(event) => change(setTag)(event.target.value)}
        />
      </Filters>
      <Card>
        {loading && runs.length === 0 && <Loading />}
        <FormError message={error} />
        {!loading && !error && runs.length === 0 && (
          <EmptyState
            title="Nenhuma execução"
            description={
              filtered
                ? 'Nenhuma execução com esses filtros.'
                : 'As execuções aparecem aqui assim que a primeira rodar.'
            }
          />
        )}
        {runs.length > 0 && <RunsTable runs={runs} onOpen={(run) => navigate(`/runs/${run.id}`)} />}
        {totalPages > 1 && (
          <Pager>
            <Muted>
              Página {page} de {totalPages} · {totalCount} execuções
            </Muted>
            <Button size="sm" disabled={page <= 1} onClick={() => setPage(page - 1)}>
              Anterior
            </Button>
            <Button size="sm" disabled={page >= totalPages} onClick={() => setPage(page + 1)}>
              Próxima
            </Button>
          </Pager>
        )}
      </Card>
    </>
  );
}
