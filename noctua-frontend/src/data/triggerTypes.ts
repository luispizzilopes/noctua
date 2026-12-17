import type {
  DayOfWeek,
  MissedRunPolicy,
  OverlapPolicy,
  AutomationPriority,
  TriggerType,
} from '../types/automation';

export const triggerTypes: Record<TriggerType, string> = {
  Interval: 'A cada intervalo',
  FixedTimes: 'Horários fixos',
  OneTime: 'Uma vez',
  Cron: 'Expressão cron',
  Manual: 'Somente manual',
  Chained: 'Depois de outra automação',
};

export const triggerTypeOptions = (Object.keys(triggerTypes) as TriggerType[]).map((value) => ({
  value,
  label: triggerTypes[value],
}));

export const daysOfWeek: { value: DayOfWeek; label: string }[] = [
  { value: 'Sunday', label: 'Dom' },
  { value: 'Monday', label: 'Seg' },
  { value: 'Tuesday', label: 'Ter' },
  { value: 'Wednesday', label: 'Qua' },
  { value: 'Thursday', label: 'Qui' },
  { value: 'Friday', label: 'Sex' },
  { value: 'Saturday', label: 'Sáb' },
];

export const missedRunPolicies: { value: MissedRunPolicy; label: string }[] = [
  { value: 'RunOnce', label: 'Executar uma vez ao voltar' },
  { value: 'RunAll', label: 'Executar todas as perdidas' },
  { value: 'Ignore', label: 'Ignorar' },
];

export const overlapPolicies: { value: OverlapPolicy; label: string }[] = [
  { value: 'Skip', label: 'Pular a nova' },
  { value: 'Queue', label: 'Colocar na fila' },
  { value: 'CancelPrevious', label: 'Cancelar a anterior' },
];

export const priorities: { value: AutomationPriority; label: string }[] = [
  { value: 'High', label: 'Alta' },
  { value: 'Normal', label: 'Normal' },
  { value: 'Low', label: 'Baixa' },
];
