import { useState } from 'react';
import { Link, useNavigate } from 'react-router-dom';
import { ArrowLeft, Ban, RotateCw } from 'lucide-react';
import {
  Button,
  Card,
  Chip,
  ConfirmDialog,
  EmptyState,
  FormError,
  Loading,
  Select,
  StatusChip,
  Tabs,
  useToast,
} from '../../../../components/common';
import { isFinalState, runStates, triggerKinds } from '../../../../data/runStates';
import { useAutomation } from '../../../../hooks/useAutomation';
import {
  useApprovalReview,
  useResumeOptions,
  useRun,
  useRunActions,
} from '../../../../hooks/useRuns';
import { useTimelineView } from '../../../../hooks/useTimelineView';
import type { RejectMode, ResumePayload } from '../../../../types/run';
import { formatDateTime, formatDuration } from '../../../../utils/formatters';
import { RejectModal } from '../../../../components/forms/RejectModal/RejectModal';
import { ApprovalHistory } from '../ApprovalHistory/ApprovalHistory';
import { ApprovalPanel } from '../ApprovalPanel/ApprovalPanel';
import { LiveLog } from '../LiveLog/LiveLog';
import { CallbackPanel } from '../CallbackPanel/CallbackPanel';
import { PollPanel } from '../PollPanel/PollPanel';
import { ResultPanel } from '../ResultPanel/ResultPanel';
import { ResumeDialog } from '../ResumeDialog/ResumeDialog';
import { StepTimeline } from '../StepTimeline/StepTimeline';
import { StepTimelineSimple } from '../StepTimelineSimple/StepTimelineSimple';
import { TimelineViewSwitch } from '../TimelineViewSwitch/TimelineViewSwitch';
import { Actions, Body, Facts, Header, ViewBar } from './RunDetail.styles';

const BASE_TABS = [
  { id: 'timeline', label: 'Linha do tempo' },
  { id: 'approvals', label: 'Aprovações' },
  { id: 'log', label: 'Log' },
  { id: 'result', label: 'Resultado' },
];

export function RunDetail({ runId }: { runId: string }) {
  const navigate = useNavigate();
  const toast = useToast();
  const { run, loading, error, refresh } = useRun(runId);
  const { automation } = useAutomation(run?.automationId);
  const actions = useRunActions();
  const [selectedTab, setTab] = useState<string | null>(null);
  const [timelineView, setTimelineView] = useTimelineView();
  const [dialog, setDialog] = useState<'cancel' | 'rerun' | 'reject' | null>(null);
  const [resumeStep, setResumeStep] = useState<string | null>(null);
  const [rerunMode, setRerunMode] = useState<'start' | 'failed'>('start');
  const pendingApproval = run?.approvals.find((approval) => approval.decision === 'Pending');
  const { options: resumeOptions } = useResumeOptions(runId, run ? isFinalState(run.state) : false);
  const { review } = useApprovalReview(
    runId,
    pendingApproval?.id ?? null,
    pendingApproval?.expiresAtUtc ?? null,
  );

  if (loading && !run) return <Loading />;
  if (!run) {
    return (
      <EmptyState
        title="Execução não encontrada"
        description={error ?? undefined}
        action={<Button onClick={() => navigate('/runs')}>Voltar às execuções</Button>}
      />
    );
  }

  const state = runStates[run.state];
  const final = isFinalState(run.state);
  const stepNames = Object.fromEntries(
    (automation?.definition.steps ?? []).map((step) => [step.key, step.name]),
  );
  const pending = run.approvals.find((approval) => approval.decision === 'Pending');
  const resumable = new Set(resumeOptions.map((option) => option.stepKey));
  const resumeOption = resumeOptions.find((option) => option.stepKey === resumeStep);
  // Com uma aprovação esperando, a aba de aprovações abre sozinha; a escolha do usuário vale depois disso.
  const tab = selectedTab ?? (pending ? 'approvals' : 'timeline');
  const tabs = BASE_TABS.map((item) =>
    item.id === 'approvals' && run.approvals.length > 0
      ? { ...item, label: `Aprovações (${run.approvals.length})` }
      : item,
  );
  const canRerunFromFailed = run.state === 'Failed' || run.state === 'CompletedWithFailures';
  const duration = run.startedAtUtc
    ? formatDuration(
        (run.finishedAtUtc ? new Date(run.finishedAtUtc) : new Date()).getTime() -
          new Date(run.startedAtUtc).getTime(),
      )
    : '—';

  async function handleCancel() {
    const result = await actions.cancel.execute(runId);
    if (result) {
      toast.show('Cancelamento solicitado.', 'success');
      setDialog(null);
      refresh();
    }
  }

  async function handleRerun() {
    const result = await actions.rerun.execute(runId, rerunMode === 'failed');
    if (result) {
      toast.show('Nova execução criada.', 'success');
      setDialog(null);
      navigate(`/runs/${result.id}`);
    }
  }

  async function handlePollNow(stepRunId: string) {
    actions.pollNow.reset();
    const result = await actions.pollNow.execute(runId, stepRunId);
    if (result !== null) refresh();
  }

  async function handleExtendCallback(minutes: number) {
    actions.extendCallback.reset();
    const result = await actions.extendCallback.execute(runId, minutes);
    if (result) {
      toast.show('Prazo do callback prorrogado.', 'success');
      refresh();
    }
  }

  async function handleSimulateCallback(stepRunId: string, body: string) {
    actions.simulateCallback.reset();
    const result = await actions.simulateCallback.execute(runId, stepRunId, body);
    if (result !== null) {
      toast.show('Callback manual enviado.', 'success');
      refresh();
    }
  }

  async function handleResume(payload: ResumePayload) {
    const result = await actions.resume.execute(runId, payload);
    if (result) {
      toast.show('Nova execução criada.', 'success');
      setResumeStep(null);
      navigate(`/runs/${result.id}`);
    }
  }

  function startResume(stepKey: string) {
    actions.resume.reset();
    setResumeStep(stepKey);
  }

  async function handleApprove(editedSummary: string | null) {
    const result = await actions.approve.execute(
      runId,
      editedSummary ? { summary: editedSummary } : undefined,
    );
    if (result) {
      toast.show('Aprovada.', 'success');
      refresh();
    }
  }

  async function handleExtend(minutes: number) {
    const result = await actions.extendApproval.execute(runId, minutes);
    if (result) {
      toast.show('Prazo da aprovação prorrogado.', 'success');
      refresh();
    }
  }

  async function handleReject(mode: RejectMode, comment: string | null) {
    const result = await actions.reject.execute(runId, mode, comment);
    if (result) {
      toast.show(mode === 'Redo' ? 'A etapa será refeita.' : 'Rejeitada.', 'success');
      setDialog(null);
      refresh();
    }
  }

  return (
    <>
      <Header>
        <Button size="sm" aria-label="Voltar" onClick={() => navigate('/runs')}>
          <ArrowLeft size={14} />
        </Button>
        <h2>
          <Link to={`/automations/${run.automationId}`}>{run.automationName}</Link>
        </h2>
        <StatusChip tone={state.tone} label={state.label} />
        {run.isTest && <Chip tone="violet">Teste</Chip>}
        {run.unrestricted && <Chip tone="err">Sem restrições</Chip>}
        <Actions>
          {!final && (
            <Button
              variant="danger"
              onClick={() => {
                actions.cancel.reset();
                setDialog('cancel');
              }}
              disabled={run.cancellationRequested}
            >
              <Ban size={14} /> {run.cancellationRequested ? 'Cancelando…' : 'Cancelar'}
            </Button>
          )}
          {final && (
            <Button
              onClick={() => {
                actions.rerun.reset();
                setRerunMode('start');
                setDialog('rerun');
              }}
            >
              <RotateCw size={14} /> Reexecutar
            </Button>
          )}
        </Actions>
      </Header>

      <Body>
        <Card>
          <Facts>
            <div>
              <dt>Gatilho</dt>
              <dd>{triggerKinds[run.trigger]}</dd>
            </div>
            <div>
              <dt>Versão da automação</dt>
              <dd>v{run.automationVersion}</dd>
            </div>
            <div>
              <dt>Previsto</dt>
              <dd>{formatDateTime(run.scheduledAtUtc)}</dd>
            </div>
            <div>
              <dt>Iniciada</dt>
              <dd>{formatDateTime(run.startedAtUtc)}</dd>
            </div>
            <div>
              <dt>Terminou</dt>
              <dd>{formatDateTime(run.finishedAtUtc)}</dd>
            </div>
            <div>
              <dt>Duração</dt>
              <dd>{duration}</dd>
            </div>
            {run.resumeAtUtc && !final && (
              <div>
                <dt>Segue em</dt>
                <dd>{formatDateTime(run.resumeAtUtc)}</dd>
              </div>
            )}
            {run.rerunOfId && (
              <div>
                <dt>Reexecução de</dt>
                <dd>
                  <Link to={`/runs/${run.rerunOfId}`}>execução anterior</Link>
                </dd>
              </div>
            )}
            {run.resumeOrigin && (
              <div>
                <dt>Retomada a partir de</dt>
                <dd>{stepNames[run.resumeOrigin.fromStepKey] ?? run.resumeOrigin.fromStepKey}</dd>
              </div>
            )}
            {run.resumeOrigin?.instructionOverride && (
              <div>
                <dt>Instrução ajustada</dt>
                <dd>{run.resumeOrigin.instructionOverride}</dd>
              </div>
            )}
            {run.resumeOrigin && Object.keys(run.resumeOrigin.variableOverrides).length > 0 && (
              <div>
                <dt>Variáveis ajustadas</dt>
                <dd>
                  {Object.entries(run.resumeOrigin.variableOverrides)
                    .map(([name, value]) => `${name} = ${value}`)
                    .join(', ')}
                </dd>
              </div>
            )}
          </Facts>
          {run.reason && <p>{run.reason}</p>}
        </Card>

        <Tabs items={tabs} active={tab} onChange={setTab} />
        {tab === 'timeline' && (
          <>
            <ViewBar>
              <TimelineViewSwitch value={timelineView} onChange={setTimelineView} />
            </ViewBar>
            <CallbackPanel
              run={run}
              stepNames={stepNames}
              extending={actions.extendCallback.loading}
              simulating={actions.simulateCallback.loading}
              error={actions.extendCallback.error ?? actions.simulateCallback.error}
              onExtend={handleExtendCallback}
              onSimulate={handleSimulateCallback}
            />
            <PollPanel
              run={run}
              stepNames={stepNames}
              polling={actions.pollNow.loading}
              error={actions.pollNow.error}
              onPollNow={handlePollNow}
            />
            {timelineView === 'detailed' ? (
              <StepTimeline
                run={run}
                stepNames={stepNames}
                onResume={final ? startResume : undefined}
                resumable={resumable}
              />
            ) : (
              <StepTimelineSimple
                run={run}
                stepNames={stepNames}
                onResume={final ? startResume : undefined}
                resumable={resumable}
              />
            )}
          </>
        )}
        {tab === 'approvals' && (
          <>
            {pending && (
              <ApprovalPanel
                run={run}
                approval={pending}
                stepNames={stepNames}
                review={review}
                approving={actions.approve.loading}
                error={actions.approve.error}
                extending={actions.extendApproval.loading}
                extendError={actions.extendApproval.error}
                onApprove={handleApprove}
                onExtend={handleExtend}
                onReject={() => {
                  actions.reject.reset();
                  setDialog('reject');
                }}
              />
            )}
            {run.approvals.length === 0 && (
              <EmptyState
                title="Sem aprovações"
                description="Esta execução não passou por nenhuma etapa que peça aprovação."
              />
            )}
            <ApprovalHistory approvals={run.approvals} stepNames={stepNames} />
          </>
        )}
        {tab === 'log' && <LiveLog runId={runId} live={!final} />}
        {tab === 'result' && <ResultPanel run={run} />}
      </Body>

      {dialog === 'cancel' && (
        <ConfirmDialog
          title="Cancelar execução"
          confirmLabel="Cancelar execução"
          danger
          loading={actions.cancel.loading}
          error={actions.cancel.error}
          onConfirm={handleCancel}
          onCancel={() => setDialog(null)}
        >
          O que já foi feito não é desfeito; o resultado lista as alterações parciais (RN-E04).
        </ConfirmDialog>
      )}
      {dialog === 'rerun' && (
        <ConfirmDialog
          title="Reexecutar"
          confirmLabel="Reexecutar"
          loading={actions.rerun.loading}
          error={actions.rerun.error}
          onConfirm={handleRerun}
          onCancel={() => setDialog(null)}
        >
          <Select
            label="Reexecutar"
            value={rerunMode}
            onChange={(event) => setRerunMode(event.target.value as 'start' | 'failed')}
            options={[
              { value: 'start', label: 'Do início' },
              ...(canRerunFromFailed
                ? [
                    {
                      value: 'failed',
                      label: 'A partir da etapa que falhou (reaproveita as saídas)',
                    },
                  ]
                : []),
            ]}
          />
        </ConfirmDialog>
      )}
      {resumeOption && (
        <ResumeDialog
          option={resumeOption}
          stepNames={stepNames}
          variables={automation?.definition.variables ?? []}
          current={run.variables}
          loading={actions.resume.loading}
          error={actions.resume.error}
          onConfirm={handleResume}
          onClose={() => setResumeStep(null)}
        />
      )}
      {dialog === 'reject' && (
        <RejectModal
          loading={actions.reject.loading}
          error={actions.reject.error}
          onReject={handleReject}
          onClose={() => setDialog(null)}
        />
      )}
      <FormError message={error && run ? error : null} />
    </>
  );
}
