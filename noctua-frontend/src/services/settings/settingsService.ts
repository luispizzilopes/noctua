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

// Hosts de rede interna que as etapas HTTP podem alcançar: "host" ou "host:porta" (RN-H11).
export interface HttpHostsResponse {
  hosts: string[];
}

export const settingsService = {
  async get(): Promise<SettingsResponse> {
    const { data } = await api.get<SettingsResponse>('/api/v1/settings');
    return data;
  },

  async update(payload: SettingsPayload): Promise<SettingsResponse> {
    const { data } = await api.put<SettingsResponse>('/api/v1/settings', payload);
    return data;
  },

  async getHttpHosts(): Promise<HttpHostsResponse> {
    const { data } = await api.get<HttpHostsResponse>('/api/v1/settings/http-hosts');
    return data;
  },

  // A lista completa: o que não for enviado deixa de ser permitido.
  async updateHttpHosts(hosts: string[]): Promise<HttpHostsResponse> {
    const { data } = await api.put<HttpHostsResponse>('/api/v1/settings/http-hosts', { hosts });
    return data;
  },
};
