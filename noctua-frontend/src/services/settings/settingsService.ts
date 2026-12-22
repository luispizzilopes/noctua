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

// URL pública base e limites do callback das etapas HTTP (RN-H36, RN-H37). Sem URL pública, o endereço é o local e só chamadas
// da própria máquina chegam.
export interface CallbackSettings {
  publicBaseUrl: string | null;
  maxBodyBytes: number;
  maxPerTokenPerMinute: number;
  maxPerOriginPerMinute: number;
  defaultDeadlineMinutes: number;
  maxDeadlineMinutes: number;
}

export interface CallbackSettingsResponse extends CallbackSettings {
  /** O endereço usado enquanto não há URL pública, só para exibir o exemplo. */
  localBaseUrl: string;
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

  async getCallback(): Promise<CallbackSettingsResponse> {
    const { data } = await api.get<CallbackSettingsResponse>('/api/v1/settings/callback');
    return data;
  },

  // O documento completo: só esquema, host e porta na URL pública; os limites precisam estar nas faixas seguras.
  async updateCallback(payload: CallbackSettings): Promise<CallbackSettingsResponse> {
    const { data } = await api.put<CallbackSettingsResponse>('/api/v1/settings/callback', payload);
    return data;
  },
};
