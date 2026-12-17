import api from '../api/api';

export type DigestDestinationKind = 'Board' | 'TodoList';

export interface LimitsSettings {
  minIntervalMinutes: number;
  maxConcurrentRuns: number;
  maxRetries: number;
  failuresToSuspend: number;
  maxItemsPerRepeat: number;
  maxRedoCount: number;
  approvalDeadlineHours: number;
}

export interface RetentionSettings {
  logDays: number;
  notificationDays: number;
}

export interface QuietHoursSettings {
  enabled: boolean;
  start: string;
  end: string;
}

export interface DailyDigestSettings {
  enabled: boolean;
  time: string;
  destinationKind: DigestDestinationKind | null;
  destinationId: string | null;
}

// Mesmo formato na leitura (SettingsResponse) e na gravação (UpdateSettingsRequest, documento completo).
export interface SettingsResponse {
  timeZoneId: string;
  limits: LimitsSettings;
  retention: RetentionSettings;
  quietHours: QuietHoursSettings;
  dailyDigest: DailyDigestSettings;
  authorName: string | null;
  osAlerts: boolean;
}

export type SettingsPayload = SettingsResponse;

export const settingsService = {
  async get(): Promise<SettingsResponse> {
    const { data } = await api.get<SettingsResponse>('/api/v1/settings');
    return data;
  },

  async update(payload: SettingsPayload): Promise<SettingsResponse> {
    const { data } = await api.put<SettingsResponse>('/api/v1/settings', payload);
    return data;
  },
};
