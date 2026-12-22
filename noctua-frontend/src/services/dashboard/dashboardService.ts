import type { ExpiryAction } from '../../types/automation';
import type { QueueStatus } from '../../types/realtime';
import type { AvailabilityResponse, ClaudeCodeStatusResponse } from '../instance/instanceService';
import api from '../api/api';

export interface UsageTotals {
  runs: number;
  durationMs: number;
  inputTokens: number;
  outputTokens: number;
  costUsd: number | null;
}

export interface StateCount {
  state: string;
  count: number;
}

export interface AutomationUsage {
  automationId: string;
  automationName: string;
  runs: number;
  byState: StateCount[];
  durationMs: number;
  inputTokens: number;
  outputTokens: number;
  costUsd: number | null;
  costBudgetIgnored: boolean;
}

export interface ModelUsage {
  model: string;
  steps: number;
  durationMs: number;
  inputTokens: number;
  outputTokens: number;
  costUsd: number | null;
  switchedInSteps: number;
}

export interface UsageResponse {
  days: number;
  fromUtc: string;
  toUtc: string;
  total: UsageTotals;
  byAutomation: AutomationUsage[];
  byModel: ModelUsage[];
}

export interface PendingApproval {
  runId: string;
  automationId: string;
  automationName: string;
  sourceStepKey: string;
  sourceStepName: string;
  nextStepKey: string;
  nextStepName: string;
  requestedAtUtc: string;
  expiresAtUtc: string;
  onExpire: ExpiryAction;
  extensionCount: number;
  maxExtensions: number;
  // A etapa liberada escreve, roda comandos, abre PR, usa integrações ou envia e-mail; nulo se a versão não pôde ser lida (RN-S27).
  externalEffect: boolean | null;
}

export interface RecentFailure {
  runId: string;
  automationId: string;
  automationName: string;
  state: string;
  reason: string | null;
  finishedAtUtc: string;
}

export interface UpcomingRun {
  automationId: string;
  automationName: string;
  atUtc: string;
  localAt: string;
  timeZoneId: string;
}

export interface DashboardResponse {
  generatedAtUtc: string;
  last24h: StateCount[];
  pendingApprovals: PendingApproval[];
  recentFailures: RecentFailure[];
  nextRuns: UpcomingRun[];
  queue: QueueStatus;
  claudeCode: ClaudeCodeStatusResponse;
  availability: AvailabilityResponse;
}

export const dashboardService = {
  async get(): Promise<DashboardResponse> {
    const { data } = await api.get<DashboardResponse>('/api/v1/dashboard');
    return data;
  },

  async getUsage(days = 7, automationId?: string): Promise<UsageResponse> {
    const { data } = await api.get<UsageResponse>('/api/v1/dashboard/usage', {
      params: { days, automationId },
    });
    return data;
  },
};
