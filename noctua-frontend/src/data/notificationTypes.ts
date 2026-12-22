import type { Tone } from '../components/common';
import type {
  NotificationPriority,
  NotificationType,
} from '../services/automation/automationNotificationService';

export const notificationTypes: Record<NotificationType, { label: string; description: string }> = {
  ApprovalPending: { label: 'Aprovação pendente', description: 'Uma etapa espera a sua decisão.' },
  RunFailed: { label: 'Execução falhou', description: 'Uma execução terminou com falha.' },
  AutomationSuspended: {
    label: 'Automação suspensa por erro',
    description: 'Falhas seguidas suspenderam a automação.',
  },
  UsageLimitReached: {
    label: 'Limite de uso atingido',
    description: 'O Claude Code recusou por limite de uso.',
  },
  ActionBlocked: {
    label: 'Ação bloqueada por permissão',
    description: 'Uma etapa tentou algo que não foi liberado.',
  },
  ModelUnavailable: {
    label: 'Modelo indisponível ou trocado',
    description: 'Foi usado o modelo reserva.',
  },
  MissedRuns: {
    label: 'Execuções perdidas',
    description: 'A máquina estava desligada no horário.',
  },
  PullRequestOpened: { label: 'PR aberto', description: 'Uma etapa abriu um pull request.' },
  ApprovalExpiring: {
    label: 'Aprovação expirando',
    description: 'Falta cerca de 1 h para o prazo da aprovação.',
  },
  RunCompleted: { label: 'Execução concluída', description: 'Uma execução terminou com sucesso.' },
  RunCompletedWithoutAction: {
    label: 'Concluída sem ação',
    description: 'Terminou sem nada a fazer.',
  },
  BudgetReached: {
    label: 'Orçamento atingido',
    description: 'A automação chegou ao limite de orçamento.',
  },
  CallbackExpiring: {
    label: 'Callback expirando ou vencido',
    description: 'Falta cerca de 1 h para o prazo do callback, ou ele venceu sem chamada.',
  },
  QuietSummary: {
    label: 'Resumo do silêncio',
    description: 'O que chegou durante o horário de silêncio.',
  },
  DailySummary: { label: 'Resumo diário', description: 'Resumo das últimas 24 horas.' },
};

export const notificationPriorities: Record<NotificationPriority, { label: string; tone: Tone }> = {
  High: { label: 'Alta', tone: 'err' },
  Medium: { label: 'Média', tone: 'warn' },
  Low: { label: 'Baixa', tone: 'muted' },
};
