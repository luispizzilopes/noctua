import { useState } from 'react';
import { Link } from 'react-router-dom';
import { Check, ExternalLink, RotateCw, Send, X } from 'lucide-react';
import {
  Button,
  FormError,
  Loading,
  Muted,
  Row,
  Select,
  Stack,
  StatusChip,
  useToast,
} from '../../common';
import { taskRunStates } from '../../../data/taskStates';
import { useAutomations } from '../../../hooks/useAutomations';
import { useTaskActionsInfo, useTaskMutations } from '../../../hooks/useTaskActions';
import type { TaskKind } from '../../../services/task/taskService';
import type { TaskRunState } from '../../../types/automation';
import type { RejectMode } from '../../../types/run';
import { formatDateTime } from '../../../utils/formatters';
import { RejectModal } from '../RejectModal/RejectModal';

interface TaskActionsPanelProps {
  kind: TaskKind;
  id: string;
  runState: TaskRunState | null;
  onChanged: () => void;
}

// A partir da tarefa: abrir a execução, aprovar/rejeitar, reexecutar e disparar outra automação (RN-K06, RN-K11).
export function TaskActionsPanel({ kind, id, runState, onChanged }: TaskActionsPanelProps) {
  const { actions, loading, error, reload } = useTaskActionsInfo(kind, id);
  const mutations = useTaskMutations(kind, id);
  const { automations } = useAutomations({});
  const toast = useToast();
  const [rejecting, setRejecting] = useState(false);
  const [target, setTarget] = useState('');

  if (loading) return <Loading />;
  if (error) return <FormError message={error} />;
  if (!actions) return null;

  const done = (message: string) => {
    toast.show(message, 'success');
    reload();
    onChanged();
  };

  async function handleApprove() {
    if (await mutations.approve.execute()) done('Aprovada.');
  }

  async function handleReject(mode: RejectMode, comment: string | null) {
    if (await mutations.reject.execute(mode, comment)) {
      setRejecting(false);
      done(mode === 'Redo' ? 'A etapa será refeita.' : 'Rejeitada.');
    }
  }

  async function handleRerun(fromFailedStep: boolean) {
    if (await mutations.rerun.execute(fromFailedStep)) done('Nova execução criada.');
  }

  async function handleTrigger() {
    if (target && (await mutations.trigger.execute(target))) {
      setTarget('');
      done('Automação disparada com esta tarefa como entrada.');
    }
  }

  const state = runState ? taskRunStates[runState] : null;
  const hasAnything =
    actions.canOpenRun || actions.canApprove || actions.canReject || actions.canRerun;
  const failed = runState === 'Failed';
  const error1 = mutations.approve.error ?? mutations.rerun.error ?? mutations.trigger.error;

  return (
    <Stack $gap={12}>
      <Row $wrap>
        {state && <StatusChip tone={state.tone} label={state.label} />}
        {actions.approvalExpiresAtUtc && (
          <Muted>Aprovação expira {formatDateTime(actions.approvalExpiresAtUtc)}</Muted>
        )}
      </Row>
      {!hasAnything && <Muted>Tarefa sem execução vinculada.</Muted>}
      <Row $wrap>
        {actions.canOpenRun && actions.runId && (
          <Link to={`/runs/${actions.runId}`}>
            <Button size="sm">
              <ExternalLink size={13} /> Abrir execução
            </Button>
          </Link>
        )}
        {actions.canApprove && (
          <Button
            size="sm"
            variant="ok"
            loading={mutations.approve.loading}
            onClick={handleApprove}
          >
            <Check size={13} /> Aprovar
          </Button>
        )}
        {actions.canReject && (
          <Button
            size="sm"
            variant="danger"
            onClick={() => {
              mutations.reject.reset();
              setRejecting(true);
            }}
          >
            <X size={13} /> Rejeitar
          </Button>
        )}
        {actions.canRerun && (
          <Button size="sm" loading={mutations.rerun.loading} onClick={() => handleRerun(false)}>
            <RotateCw size={13} /> Reexecutar
          </Button>
        )}
        {actions.canRerun && failed && (
          <Button size="sm" loading={mutations.rerun.loading} onClick={() => handleRerun(true)}>
            <RotateCw size={13} /> Reexecutar da etapa que falhou
          </Button>
        )}
      </Row>
      {actions.relatedRuns.length > 0 && (
        <Muted>
          Relacionadas:{' '}
          {actions.relatedRuns.map((related, index) => (
            <span key={related.runId}>
              {index > 0 && ', '}
              <Link to={`/runs/${related.runId}`}>{related.relation}</Link>
            </span>
          ))}
        </Muted>
      )}
      <Row $wrap>
        <Select
          aria-label="Automação a disparar"
          value={target}
          onChange={(event) => setTarget(event.target.value)}
          options={[
            { value: '', label: 'Disparar outra automação com esta tarefa…' },
            ...automations
              .filter((a) => a.status === 'Active')
              .map((a) => ({ value: a.id, label: a.name })),
          ]}
        />
        <Button
          size="sm"
          disabled={!target}
          loading={mutations.trigger.loading}
          onClick={handleTrigger}
        >
          <Send size={13} /> Disparar
        </Button>
      </Row>
      <FormError message={error1} />
      {rejecting && (
        <RejectModal
          loading={mutations.reject.loading}
          error={mutations.reject.error}
          onReject={handleReject}
          onClose={() => setRejecting(false)}
        />
      )}
    </Stack>
  );
}
