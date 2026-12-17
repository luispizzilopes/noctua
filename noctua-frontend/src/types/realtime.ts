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
  'CardChanged',
  'TodoItemChanged',
  'UsageLimitReached',
  'NotificationCreated',
  'NotificationUpdated',
  'NotificationsRead',
];
