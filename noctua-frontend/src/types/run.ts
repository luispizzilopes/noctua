import type { ActionType, AutomationPriority, ConditionKind, ExpiryAction } from './automation';

export type RunState =
  | 'Scheduled'
  | 'Queued'
  | 'Running'
  | 'Waiting'
  | 'AwaitingApproval'
  | 'Completed'
  | 'CompletedWithoutAction'
  | 'CompletedWithFailures'
  | 'Failed'
  | 'Rejected'
  | 'Cancelled'
  | 'Expired'
  | 'Skipped';

export type TriggerKind = 'Manual' | 'Schedule' | 'Chained' | 'Rerun';
export type StepRunState =
  'Running' | 'Succeeded' | 'NothingFound' | 'Failed' | 'Cancelled' | 'Reused';
export type ApprovalDecision =
  'Pending' | 'Approved' | 'RejectedEnd' | 'RejectedRedo' | 'Expired' | 'AutoApproved';
export type ItemRunState = 'Pending' | 'Running' | 'Succeeded' | 'Failed' | 'NotProcessed';
export type FailureKind =
  | 'Temporary'
  | 'Configuration'
  | 'UsageLimit'
  | 'Interrupted'
  | 'Timeout'
  | 'InvalidOutput'
  | 'Permanent';
export type ResultArtifactKind = 'File' | 'Link' | 'Branch' | 'PullRequest';

export interface StepOutput {
  summary: string;
  fieldsJson: string;
}

export interface StepFailure {
  kind: FailureKind;
  message: string;
  retryAfterUtc: string | null;
  retryLimit: number | null;
}

export interface StepUsage {
  durationMs: number;
  inputTokens: number;
  outputTokens: number;
  cacheReadTokens: number;
  cacheCreationTokens: number;
  costUsd: number | null;
}

export interface StepRunDetails {
  effectiveModel: string | null;
  switchedFromModel: string | null;
  unrestricted: boolean;
  usage: StepUsage | null;
  blockedActions: { tool: string; target: string | null }[] | null;
  artifacts: {
    files: string[];
    links: string[];
    branch: string | null;
    pullRequestUrl: string | null;
  } | null;
  sessionId: string | null;
  warning: string | null;
}

export interface StepRunResponse {
  id: string;
  stepId: string;
  stepKey: string;
  itemIndex: number | null;
  attempt: number;
  state: StepRunState;
  startedAtUtc: string;
  finishedAtUtc: string | null;
  output: StepOutput | null;
  failure: StepFailure | null;
  details: StepRunDetails | null;
  // Numa passagem reaproveitada, a execução de onde a saída veio (RN-E13).
  reusedFromRunId: string | null;
  // Só nas etapas de polling: a espera entre as consultas (RN-H23).
  poll?: PollStateResponse | null;
}

export type PollPhase = 'Initial' | 'Polling';
export type PollAttemptResult = 'NoDecision' | 'Success' | 'Failure' | 'Error';
export type WaitReason = 'Delay' | 'Approval' | 'Polling' | 'Callback';
export type CallbackStatus = 'Pending' | 'Consumed' | 'Expired' | 'Cancelled';

// A espera de um callback (RN-H32). O token nunca vem da API: só o caminho mascarado (RN-H44).
export interface CallbackWaitResponse {
  id: string;
  stepRunId: string;
  stepKey: string;
  itemIndex: number | null;
  status: CallbackStatus;
  accepted: boolean;
  expiresAtUtc: string;
  extensions: number;
  maxExtensions: number;
  warnedAtUtc: string | null;
  consumedAtUtc: string | null;
  receivedManually: boolean;
  receivedBy: string | null;
  maskedPath: string;
}

export interface PollStateResponse {
  phase: PollPhase;
  attempts: number;
  consecutiveFailures: number;
  deadlineAtUtc: string | null;
  nextPollAtUtc: string | null;
  lastPollEndedAtUtc: string | null;
  inFlight: boolean;
  // Consultas já apagadas do histórico por passarem das 50 últimas (RN-H24).
  attemptsPruned: number;
}

export interface PollAttemptResponse {
  id: string;
  stepRunId: string;
  number: number;
  startedAtUtc: string;
  durationMs: number;
  httpStatus: number | null;
  result: PollAttemptResult;
  manual: boolean;
  manualBy: string | null;
  summary: string | null;
}

export interface ApprovalResponse {
  id: string;
  stepRunId: string;
  sourceStepKey: string;
  itemIndex: number | null;
  nextStepKey: string;
  requestedAtUtc: string;
  expiresAtUtc: string;
  warnedAtUtc: string | null;
  decidedAtUtc: string | null;
  decision: ApprovalDecision;
  comment: string | null;
  onExpire: ExpiryAction;
  extensionCount: number;
  maxExtensions: number;
}

// O que o usuário libera ao aprovar (RN-S29): permissões e espaço de trabalho da etapa que vai rodar.
export interface ApprovalReviewResponse {
  runId: string;
  approvalId: string;
  sourceStepKey: string;
  nextStepKey: string;
  nextStepName: string;
  actionType: ActionType;
  unrestricted: boolean;
  repeatsPerItem: boolean;
  externalEffect: boolean;
  permissions: {
    readFiles: boolean;
    writeFiles: boolean;
    deleteFiles: boolean;
    webAccess: boolean;
    allowedSites: string[];
    allowedCommands: string[];
    allowedMcpServers: string[];
    pushCode: boolean;
  };
  workspace: { id: string; name: string; path: string } | null;
  expiresAtUtc: string;
  onExpire: ExpiryAction;
  extensionCount: number;
  maxExtensions: number;
}

export interface ItemRunResponse {
  repeatStepKey: string;
  index: number;
  value: string;
  state: ItemRunState;
  summary: string | null;
  failureMessage: string | null;
}

export interface ConditionEvaluationResponse {
  stepRunId: string;
  linkIndex: number;
  kind: ConditionKind;
  result: boolean;
  reason: string | null;
}

export interface RunSummaryResponse {
  id: string;
  automationId: string;
  automationName: string;
  automationVersion: number;
  state: RunState;
  trigger: TriggerKind;
  isTest: boolean;
  scheduledAtUtc: string;
  startedAtUtc: string | null;
  finishedAtUtc: string | null;
  wasDelayed: boolean;
  reason: string | null;
}

export interface RunResponse extends RunSummaryResponse {
  priority: AutomationPriority;
  variables: Record<string, string>;
  createdAtUtc: string;
  rerunOfId: string | null;
  startFromStepKey: string | null;
  nextStepKey: string | null;
  resumeAtUtc: string | null;
  cancellationRequested: boolean;
  partialChanges: string[];
  unrestricted: boolean;
  steps: StepRunResponse[];
  approvals: ApprovalResponse[];
  items: ItemRunResponse[];
  outputVersions: {
    stepRunId: string;
    version: number;
    output: StepOutput;
    edited: boolean;
    createdAtUtc: string;
  }[];
  evaluations: ConditionEvaluationResponse[];
  originRunId: string | null;
  triggerId: string | null;
  resumeOrigin: ResumeOrigin | null;
  waitReason?: WaitReason | null;
  pollAttempts?: PollAttemptResponse[] | null;
  callbackWaits?: CallbackWaitResponse[] | null;
}

// De onde uma execução retomada veio e os ajustes que valeram só para ela (RN-E13, RN-E14).
export interface ResumeOrigin {
  runId: string;
  fromStepKey: string;
  instructionOverride: string | null;
  variableOverrides: Record<string, string>;
}

export type ResumeEffectKind = 'pull-request' | 'branch' | 'file' | 'link';

// O que uma etapa reaproveitada já fez fora do Noctua (RN-E14).
export interface ResumeEffect {
  stepKey: string;
  stepName: string;
  kind: ResumeEffectKind;
  value: string;
}

// Uma etapa do caminho percorrido que pode ser o ponto de partida de uma retomada (RN-E12).
export interface ResumeStepOption {
  stepKey: string;
  stepName: string;
  state: StepRunState;
  insideRepeat: boolean;
  startStepKey: string;
  startStepName: string;
  reusedStepKeys: string[];
  reusedOutputsAtUtc: string | null;
  effects: ResumeEffect[];
  // Reexecutar uma etapa de polling reenvia a requisição inicial e recomeça as consultas (RN-H26); a de callback gera outro endereço (RN-H39).
  warning?: string | null;
}

export interface ResumeOptionsResponse {
  runId: string;
  automationVersion: number;
  steps: ResumeStepOption[];
}

export interface ResumePayload {
  fromStepKey: string;
  instructionOverride?: string | null;
  variableOverrides?: Record<string, string>;
}

export interface ResultStep {
  stepKey: string;
  itemIndex: number | null;
  attempt: number;
  state: StepRunState;
  summary: string | null;
  model: string | null;
  durationMs: number;
  usage: StepUsage | null;
  failure: string | null;
}

export interface ResultArtifact {
  kind: ResultArtifactKind;
  label: string;
  target: string;
  stepKey: string;
  itemIndex: number | null;
}

export interface RunResult {
  state: RunState;
  reason: string | null;
  isTest: boolean;
  wasDelayed: boolean;
  unrestricted: boolean;
  startedAtUtc: string | null;
  finishedAtUtc: string | null;
  durationMs: number;
  steps: ResultStep[];
  artifacts: ResultArtifact[];
  models: string[];
  usage: StepUsage | null;
  blockedActions: { stepKey: string; tool: string; target: string | null }[];
  unprocessedItems: { stepKey: string; index: number; value: string }[];
  warnings: string[];
}

// Linha do log, igual na leitura por REST e no evento RunLogAppended.
export interface LogEntry {
  timestamp: string;
  stepRunId: string;
  attempt: number;
  type: string;
  payload: Record<string, unknown>;
}

export interface RunFilter {
  automationId?: string;
  state?: RunState;
  from?: string;
  to?: string;
  tag?: string;
  folderId?: string;
  includeSubfolders?: boolean;
}

export type RejectMode = 'End' | 'Redo';
