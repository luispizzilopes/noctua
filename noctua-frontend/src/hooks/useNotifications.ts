import { useCallback } from 'react';
import { useOnReconnect, useRealtimeEvent } from '../contexts/RealtimeContext';
import {
  notificationService,
  type NotificationAction,
  type NotificationFilter,
} from '../services/notification/notificationService';
import type { RejectMode } from '../types/run';
import { useFetch } from './useFetch';
import { useMutation } from './useMutation';

export const NOTIFICATIONS_PAGE_SIZE = 20;

// Central: lista filtrada e paginada, atualizada pelos eventos de notificação.
export function useNotifications(filter: NotificationFilter, page: number) {
  const { type, priority, automationId, read } = filter;
  const { data, loading, error, reload, refresh } = useFetch(
    () =>
      notificationService.getAll(
        { type, priority, automationId, read },
        page,
        NOTIFICATIONS_PAGE_SIZE,
      ),
    [type, priority, automationId, read, page],
  );

  useRealtimeEvent('NotificationCreated', refresh);
  useRealtimeEvent('NotificationUpdated', refresh);
  useRealtimeEvent('NotificationsRead', refresh);
  useRealtimeEvent('NotificationsDeleted', refresh);
  useOnReconnect(refresh);

  return {
    notifications: data?.items ?? [],
    totalPages: data?.totalPages ?? 0,
    totalCount: data?.totalCount ?? 0,
    loading,
    error,
    reload,
  };
}

export function useNotificationActions() {
  const markRead = useMutation(useCallback((id: string) => notificationService.markRead(id), []));
  const markAllRead = useMutation(useCallback(() => notificationService.markAllRead(), []));
  const remove = useMutation(useCallback((id: string) => notificationService.remove(id), []));
  const removeAll = useMutation(useCallback(() => notificationService.removeAll(), []));
  const act = useMutation(
    useCallback(
      (id: string, action: NotificationAction, rejectMode?: RejectMode, comment?: string | null) =>
        notificationService.act(id, action, rejectMode, comment),
      [],
    ),
  );
  return { markRead, markAllRead, remove, removeAll, act };
}
