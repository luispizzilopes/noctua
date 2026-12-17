import { useState } from 'react';
import { Link, useNavigate } from 'react-router-dom';
import { Check, X } from 'lucide-react';
import {
  Button,
  Card,
  Chip,
  EmptyState,
  FormError,
  ListItem,
  Loading,
  Muted,
  OwlEye,
  PageHeader,
  Row,
  Spacer,
  Stack,
  Table,
  useToast,
} from '../../components/common';
import { RejectModal } from '../../components/forms/RejectModal/RejectModal';
import { runStates } from '../../data/runStates';
import { useDashboard, useUsage } from '../../hooks/useDashboard';
import { useRunActions } from '../../hooks/useRuns';
import type { PendingApproval } from '../../services/dashboard/dashboardService';
import type { RejectMode, RunState } from '../../types/run';
import {
  formatCost,
  formatDateTime,
  formatDuration,
  formatRelative,
  formatTokens,
} from '../../utils/formatters';
import {
  Block,
  Fixed,
  Grow,
  Now,
  NowFigure,
  NowHead,
  Stat,
  Top,
  Two,
} from './DashboardPage.styles';

const OK: RunState[] = ['Completed', 'CompletedWithoutAction'];
const BAD: RunState[] = ['Failed', 'CompletedWithFailures', 'Expired', 'Rejected'];

export function DashboardPage() {
  const navigate = useNavigate();
  const toast = useToast();
  const { dashboard, loading, error, reload } = useDashboard();
  const { usage } = useUsage(7);
  const actions = useRunActions();
  const [rejecting, setRejecting] = useState<PendingApproval | null>(null);

  if (loading && !dashboard) return <Loading />;
  if (!dashboard) return <FormError message={error} />;

  const count = (states: RunState[]) =>
    dashboard.last24h
      .filter((entry) => states.includes(entry.state as RunState))
      .reduce((sum, entry) => sum + entry.count, 0);
  const total = dashboard.last24h.reduce((sum, entry) => sum + entry.count, 0);
  const running = dashboard.queue.running;

  async function handleApprove(approval: PendingApproval) {
    const result = await actions.approve.execute(approval.runId);
    if (result) {
      toast.show('Aprovada.', 'success');
      reload();
    } else toast.show(actions.approve.error ?? 'Não foi possível aprovar.', 'error');
  }

  async function handleReject(mode: RejectMode, comment: string | null) {
    if (!rejecting) return;
    const result = await actions.reject.execute(rejecting.runId, mode, comment);
    if (result) {
      toast.show('Rejeitada.', 'success');
      setRejecting(null);
      reload();
    }
  }

  return (
    <>
      <PageHeader title="Painel" subtitle="Resumo das últimas 24 horas" />
      <Top>
        <Now $live={running > 0}>
          <NowHead>
            <OwlEye open={running > 0} size={24} />
            {running > 0 ? 'Rodando agora' : 'Em vigília'}
          </NowHead>
          <NowFigure>
            {running > 0
              ? `${running} ${running === 1 ? 'execução' : 'execuções'}`
              : dashboard.nextRuns[0]
                ? formatDateTime(dashboard.nextRuns[0].localAt)
                : 'Nada agendado'}
            <small>
              {running > 0
                ? `${dashboard.queue.queued} na fila · limite de ${dashboard.queue.maxConcurrentRuns} simultâneas`
                : dashboard.nextRuns[0]
                  ? `Próxima execução: ${dashboard.nextRuns[0].automationName}`
                  : 'Ative uma automação com gatilho para ver a próxima execução'}
            </small>
          </NowFigure>
        </Now>
        <Stat>
          <span>Execuções em 24 h</span>
          <strong>{total}</strong>
        </Stat>
        <Stat>
          <span>Concluídas</span>
          <strong>{count(OK)}</strong>
        </Stat>
        <Stat>
          <span>Com falha ou recusadas</span>
          <strong>{count(BAD)}</strong>
        </Stat>
        <Stat>
          <span>Aprovações pendentes</span>
          <strong>{dashboard.pendingApprovals.length}</strong>
        </Stat>
      </Top>

      {!dashboard.claudeCode.ready && (
        <Block>
          <Card>
            <Row>
              <Chip tone="err">Claude Code sem acesso</Chip>
              <Muted>
                {dashboard.claudeCode.message ?? 'Verifique a instalação e o login do Claude Code.'}
              </Muted>
              <Link to="/settings">Configurações</Link>
            </Row>
          </Card>
        </Block>
      )}
      {dashboard.availability.warning && (
        <Block>
          <Card>
            <Muted>{dashboard.availability.warning}</Muted>
          </Card>
        </Block>
      )}

      {dashboard.pendingApprovals.length > 0 && (
        <Block>
          <Card title="Aprovações pendentes">
            {dashboard.pendingApprovals.map((approval) => (
              <ListItem key={approval.runId}>
                <Stack $gap={2}>
                  <Link to={`/runs/${approval.runId}`}>
                    <strong>{approval.automationName}</strong>
                  </Link>
                  <Muted>
                    Próxima etapa: {approval.nextStepKey} · expira{' '}
                    {formatRelative(approval.expiresAtUtc)}
                  </Muted>
                </Stack>
                <Spacer />
                <Button
                  size="sm"
                  variant="ok"
                  loading={actions.approve.loading}
                  onClick={() => handleApprove(approval)}
                >
                  <Check size={13} /> Aprovar
                </Button>
                <Button
                  size="sm"
                  variant="danger"
                  onClick={() => {
                    actions.reject.reset();
                    setRejecting(approval);
                  }}
                >
                  <X size={13} /> Rejeitar
                </Button>
              </ListItem>
            ))}
          </Card>
        </Block>
      )}

      <Two>
        <Card title="Próximas execuções">
          {dashboard.nextRuns.length === 0 ? (
            <EmptyState
              title="Nada agendado"
              description="Ative uma automação com gatilho para ver as próximas execuções."
            />
          ) : (
            dashboard.nextRuns.map((run) => (
              <ListItem key={`${run.automationId}-${run.atUtc}`}>
                <Grow>
                  <Link to={`/automations/${run.automationId}`}>{run.automationName}</Link>
                </Grow>
                <Fixed>{formatDateTime(run.localAt)}</Fixed>
              </ListItem>
            ))
          )}
        </Card>
        <Card title="Falhas recentes">
          {dashboard.recentFailures.length === 0 ? (
            <EmptyState title="Sem falhas recentes" />
          ) : (
            dashboard.recentFailures.map((failure) => (
              <ListItem key={failure.runId}>
                <Grow>
                  <Link to={`/runs/${failure.runId}`}>{failure.automationName}</Link>
                  {failure.reason && <Muted>{failure.reason}</Muted>}
                </Grow>
                <Chip tone={runStates[failure.state as RunState]?.tone ?? 'err'}>
                  {runStates[failure.state as RunState]?.label ?? failure.state}
                </Chip>
                <Fixed>{formatRelative(failure.finishedAtUtc)}</Fixed>
              </ListItem>
            ))
          )}
        </Card>
      </Two>

      <Card title="Consumo nos últimos 7 dias">
        {!usage || usage.byAutomation.length === 0 ? (
          <EmptyState title="Sem consumo no período" />
        ) : (
          <>
            <Row $wrap>
              <Chip>{usage.total.runs} execuções</Chip>
              <Chip>{formatDuration(usage.total.durationMs)}</Chip>
              <Chip>
                {formatTokens(usage.total.inputTokens)} entrada /{' '}
                {formatTokens(usage.total.outputTokens)} saída
              </Chip>
              <Chip>{formatCost(usage.total.costUsd)}</Chip>
            </Row>
            <Table>
              <thead>
                <tr>
                  <th>Automação</th>
                  <th>Execuções</th>
                  <th>Tempo</th>
                  <th>Tokens</th>
                  <th>Custo</th>
                </tr>
              </thead>
              <tbody>
                {usage.byAutomation.map((row) => (
                  <tr
                    key={row.automationId}
                    onClick={() => navigate(`/automations/${row.automationId}`)}
                  >
                    <td>
                      {row.automationName}{' '}
                      {row.costBudgetIgnored && <Chip tone="warn">custo fora do orçamento</Chip>}
                    </td>
                    <td>{row.runs}</td>
                    <td>{formatDuration(row.durationMs)}</td>
                    <td>
                      {formatTokens(row.inputTokens)} / {formatTokens(row.outputTokens)}
                    </td>
                    <td>{formatCost(row.costUsd)}</td>
                  </tr>
                ))}
              </tbody>
            </Table>
          </>
        )}
      </Card>

      {rejecting && (
        <RejectModal
          loading={actions.reject.loading}
          error={actions.reject.error}
          onReject={handleReject}
          onClose={() => setRejecting(null)}
        />
      )}
    </>
  );
}
