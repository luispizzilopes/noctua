import type { PaginatedResult } from '../../types/pagination';
import type { RejectMode } from '../../types/run';
import type {
  NotificationPriority,
  NotificationType,
} from '../automation/automationNotificationService';
import api from '../api/api';

export type NotificationAction =
  | 'Approve'
  | 'Reject'
  | 'Rerun'
  | 'Reactivate'
  | 'RunNow'
  | 'OpenSettings'
  | 'GrantPermission'
  | 'ExtendCallback';
export type NotificationLinkKind = 'None' | 'Run' | 'RunLog' | 'Automation';

export interface NotificationResponse {
  id: string;
  type: NotificationType;
  priority: NotificationPriority;
  title: string;
  message: string;
  automationId: string | null;
  automationName: string | null;
  runId: string | null;
  linkKind: NotificationLinkKind;
  linkTargetId: string | null;
  count: number;
  firstAtUtc: string;
  lastAtUtc: string;
  alert: boolean;
  read: boolean;
  readAtUtc: string | null;
  resolved: boolean;
  resolvedAtUtc: string | null;
  actions: NotificationAction[];
}

export interface NotificationFilter {
  type?: NotificationType;
  priority?: NotificationPriority;
  automationId?: string;
  read?: boolean;
}

export const notificationService = {
  async getAll(
    filter: NotificationFilter = {},
    page = 1,
    pageSize = 20,
  ): Promise<PaginatedResult<NotificationResponse>> {
    const { data } = await api.get<PaginatedResult<NotificationResponse>>('/api/v1/notifications', {
      params: { ...filter, page, pageSize },
    });
    return data;
  },

  async getUnreadCount(): Promise<number> {
    const { data } = await api.get<{ unread: number }>('/api/v1/notifications/unread-count');
    return data.unread;
  },

  async markRead(id: string): Promise<void> {
    await api.post(`/api/v1/notifications/${id}/read`);
  },

  async markAllRead(): Promise<void> {
    await api.post('/api/v1/notifications/read-all');
  },

  // Exclui da central (RN-N13): o que a notificação avisava não muda.
  async remove(id: string): Promise<void> {
    await api.delete(`/api/v1/notifications/${id}`);
  },

  async removeAll(): Promise<void> {
    await api.delete('/api/v1/notifications');
  },

  async act(
    id: string,
    action: NotificationAction,
    rejectMode?: RejectMode,
    comment?: string | null,
  ): Promise<NotificationResponse> {
    const { data } = await api.post<NotificationResponse>(
      `/api/v1/notifications/${id}/actions/${action}`,
      {
        rejectMode,
        comment,
      },
    );
    return data;
  },
};
