// Eventos enviados pelo hub /hubs/noctua (Application/Common/RealtimeEvents.cs); camelCase no JSON.
export interface QueueStatus {
  running: number;
  queued: number;
  waiting: number;
  maxConcurrentRuns: number;
  pausedUntilUtc: string | null;
}

export interface RunStateChangedPayload {
  runId: string;
  automationId: string;
  from: string | null;
  to: string;
}

// Uma consulta de polling terminou (RN-H24); a tela da execução recarrega e a lista cresce sem recarregar a página.
export interface PollAttemptPayload {
  runId: string;
  automationId: string;
  stepKey: string;
  stepRunId: string;
  number: number;
  httpStatus: number | null;
  result: string;
  nextPollAtUtc: string | null;
}

// A espera de um callback mudou (RN-H32, RN-H38, RN-H43): a tela da execução recarrega sozinha. Nenhum evento leva o token.
export interface CallbackEventPayload {
  runId: string;
  automationId: string;
  stepKey: string;
  stepRunId?: string;
  expiresAtUtc?: string;
  manual?: boolean;
  followed?: boolean;
}

export interface RunLogEntryPayload {
  timestamp: string;
  attempt: number;
  type: string;
  payload: unknown;
}

export interface RunLogAppendedPayload {
  runId: string;
  stepRunId: string;
  entries: RunLogEntryPayload[];
}

export interface CardChangedPayload {
  cardId: string;
  boardId: string;
  change: string;
}

export interface TodoItemChangedPayload {
  itemId: string;
  todoListId: string;
  change: string;
}

// Também é o payload de NotificationsDeleted: os ids afetados (ou todos) e o contador de não lidas depois do evento.
export interface NotificationsReadPayload {
  ids: string[];
  all: boolean;
  unread: number;
}

export interface UsageLimitReachedPayload {
  [key: string]: unknown;
}

import type { NotificationResponse } from '../services/notification/notificationService';

export interface RealtimeEventMap {
  RunStateChanged: RunStateChangedPayload;
  QueueStatusChanged: QueueStatus;
  RunLogAppended: RunLogAppendedPayload;
  'poll-attempt': PollAttemptPayload;
  'callback-waiting': CallbackEventPayload;
  'callback-received': CallbackEventPayload;
  'callback-expired': CallbackEventPayload;
  'callback-extended': CallbackEventPayload;
  CardChanged: CardChangedPayload;
  TodoItemChanged: TodoItemChangedPayload;
  UsageLimitReached: UsageLimitReachedPayload;
  NotificationCreated: NotificationResponse;
  NotificationUpdated: NotificationResponse;
  NotificationsRead: NotificationsReadPayload;
  NotificationsDeleted: NotificationsReadPayload;
}

export type RealtimeEventName = keyof RealtimeEventMap;

export const REALTIME_EVENTS: RealtimeEventName[] = [
  'RunStateChanged',
  'QueueStatusChanged',
  'RunLogAppended',
  'poll-attempt',
  'callback-waiting',
  'callback-received',
  'callback-expired',
  'callback-extended',
  'CardChanged',
  'TodoItemChanged',
  'UsageLimitReached',
  'NotificationCreated',
  'NotificationUpdated',
  'NotificationsRead',
  'NotificationsDeleted',
];
