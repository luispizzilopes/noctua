import type { Tone } from '../components/common';
import type { TaskCreationMode, TaskRunState } from '../types/automation';

export const taskRunStates: Record<TaskRunState, { label: string; tone: Tone }> = {
  Running: { label: 'Em andamento', tone: 'info' },
  Succeeded: { label: 'Concluída', tone: 'ok' },
  Failed: { label: 'Falhou', tone: 'err' },
  AwaitingApproval: { label: 'Aguardando aprovação', tone: 'warn' },
  CompletedWithoutAction: { label: 'Concluída sem ação', tone: 'muted' },
  Cancelled: { label: 'Cancelada', tone: 'muted' },
};

export const taskCreationModes: { value: TaskCreationMode; label: string; hint: string }[] = [
  {
    value: 'PerRun',
    label: 'Uma tarefa por execução',
    hint: 'O cartão acompanha o estado da execução.',
  },
  { value: 'PerStep', label: 'Uma tarefa por etapa', hint: 'Cada etapa gera a própria tarefa.' },
  {
    value: 'PerItem',
    label: 'Uma tarefa por item encontrado',
    hint: 'Cada item do retorno vira uma tarefa.',
  },
  {
    value: 'OnlyOnExceptions',
    label: 'Só em exceções',
    hint: 'Só falhas e aprovações geram tarefa.',
  },
];
