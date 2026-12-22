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
  CardChanged: CardChangedPayload;
  TodoItemChanged: TodoItemChangedPayload;
  UsageLimitReached: UsageLimitReachedPayload;
  NotificationCreated: NotificationResponse;
  NotificationUpdated: NotificationResponse;
  NotificationsRead: NotificationsReadPayload;
}

export type RealtimeEventName = keyof RealtimeEventMap;

export const REALTIME_EVENTS: RealtimeEventName[] = [
  'RunStateChanged',
  'QueueStatusChanged',
  'RunLogAppended',
  'poll-attempt',
  'CardChanged',
  'TodoItemChanged',
  'UsageLimitReached',
  'NotificationCreated',
  'NotificationUpdated',
  'NotificationsRead',
];
