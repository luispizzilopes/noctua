import type { Tone } from '../components/common';
import type { ApprovalDecision, StepRunState, TriggerKind } from '../types/run';
import type { RunState } from '../types/run';

export const runStates: Record<RunState, { label: string; tone: Tone }> = {
  Scheduled: { label: 'Agendada', tone: 'muted' },
  Queued: { label: 'Na fila', tone: 'info' },
  Running: { label: 'Rodando', tone: 'info' },
  Waiting: { label: 'Aguardando', tone: 'muted' },
  AwaitingApproval: { label: 'Aguardando aprovação', tone: 'warn' },
  Completed: { label: 'Concluída', tone: 'ok' },
  CompletedWithoutAction: { label: 'Concluída sem ação', tone: 'muted' },
  CompletedWithFailures: { label: 'Concluída com falhas', tone: 'warn' },
  Failed: { label: 'Falhou', tone: 'err' },
  Rejected: { label: 'Rejeitada', tone: 'warn' },
  Cancelled: { label: 'Cancelada', tone: 'muted' },
  Expired: { label: 'Expirada', tone: 'warn' },
  Skipped: { label: 'Pulada', tone: 'muted' },
};

// Estados finais: a execução terminou e não muda mais (RunState.IsFinal no backend).
export const FINAL_STATES: RunState[] = [
  'Completed',
  'CompletedWithoutAction',
  'CompletedWithFailures',
  'Failed',
  'Rejected',
  'Cancelled',
  'Expired',
  'Skipped',
];

export const isFinalState = (state: RunState) => FINAL_STATES.includes(state);

export const stepRunStates: Record<StepRunState, { label: string; tone: Tone }> = {
  Running: { label: 'Rodando', tone: 'info' },
  Succeeded: { label: 'Concluída', tone: 'ok' },
  NothingFound: { label: 'Nada encontrado', tone: 'muted' },
  Failed: { label: 'Falhou', tone: 'err' },
  Cancelled: { label: 'Cancelada', tone: 'muted' },
  Reused: { label: 'Reaproveitada', tone: 'violet' },
};

export const triggerKinds: Record<TriggerKind, string> = {
  Manual: 'Manual',
  Schedule: 'Agendada',
  Chained: 'Encadeada',
  Rerun: 'Reexecução',
};

export const approvalDecisions: Record<ApprovalDecision, string> = {
  Pending: 'Pendente',
  Approved: 'Aprovada',
  RejectedEnd: 'Rejeitada (encerrou)',
  RejectedRedo: 'Rejeitada (refazer)',
  Expired: 'Expirada',
  AutoApproved: 'Aprovada automaticamente',
};
