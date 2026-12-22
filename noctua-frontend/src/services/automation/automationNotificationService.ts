import api from '../api/api';

export type NotificationType =
  | 'ApprovalPending'
  | 'RunFailed'
  | 'AutomationSuspended'
  | 'UsageLimitReached'
  | 'ActionBlocked'
  | 'ModelUnavailable'
  | 'MissedRuns'
  | 'PullRequestOpened'
  | 'ApprovalExpiring'
  | 'RunCompleted'
  | 'RunCompletedWithoutAction'
  | 'BudgetReached'
  | 'CallbackExpiring'
  | 'QuietSummary'
  | 'DailySummary';
export type NotificationPriority = 'High' | 'Medium' | 'Low';
export type NotificationMuteMode = 'Off' | 'OneHour' | 'OneDay' | 'UntilReactivated';

export interface NotificationPreferenceResponse {
  type: NotificationType;
  priority: NotificationPriority;
  enabled: boolean;
  configurable: boolean;
}

export interface NotificationSettingsResponse {
  automationId: string;
  preferences: NotificationPreferenceResponse[];
  muted: boolean;
  mutedUntilUtc: string | null;
  mutedIndefinitely: boolean;
}

export const automationNotificationService = {
  async get(automationId: string): Promise<NotificationSettingsResponse> {
    const { data } = await api.get<NotificationSettingsResponse>(
      `/api/v1/automations/${automationId}/notification-preferences`,
    );
    return data;
  },

  async updatePreferences(
    automationId: string,
    preferences: Partial<Record<NotificationType, boolean>>,
  ): Promise<NotificationSettingsResponse> {
    const { data } = await api.put<NotificationSettingsResponse>(
      `/api/v1/automations/${automationId}/notification-preferences`,
      { preferences },
    );
    return data;
  },

  async mute(
    automationId: string,
    mode: NotificationMuteMode,
  ): Promise<NotificationSettingsResponse> {
    const { data } = await api.post<NotificationSettingsResponse>(
      `/api/v1/automations/${automationId}/notifications/mute`,
      { mode },
    );
    return data;
  },
};
