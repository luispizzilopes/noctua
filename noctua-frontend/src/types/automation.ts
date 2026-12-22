// Documento da automação (Domain/Modules/Automation/Documents/AutomationDocument.cs), camelCase no JSON.
// Compartilhado entre lista, editor, fluxo, execuções e importação.

export type DestinationKind = 'Board' | 'TodoList';
export type ReturnFieldType = 'Text' | 'Number' | 'Boolean' | 'TextList' | 'ObjectList' | 'Html';
export type ConditionKind = 'Status' | 'Field' | 'NaturalLanguage' | 'Otherwise';
export type StatusConditionValue = 'Success' | 'Failure' | 'NothingFound';
export type ConditionOperator =
  | 'Equals'
  | 'NotEquals'
  | 'GreaterThan'
  | 'GreaterThanOrEqual'
  | 'LessThan'
  | 'LessThanOrEqual'
  | 'Contains'
  | 'IsEmpty'
  | 'IsNotEmpty';
export type TriggerType = 'Interval' | 'FixedTimes' | 'OneTime' | 'Cron' | 'Manual' | 'Chained';
export type TaskCreationMode = 'PerRun' | 'PerStep' | 'PerItem' | 'OnlyOnExceptions';
export type MissedRunPolicy = 'Ignore' | 'RunOnce' | 'RunAll';
export type OverlapPolicy = 'Skip' | 'Queue' | 'CancelPrevious';
export type AutomationPriority = 'High' | 'Normal' | 'Low';
export type TaskRunState =
  'Running' | 'Succeeded' | 'Failed' | 'AwaitingApproval' | 'CompletedWithoutAction' | 'Cancelled';
export type ActionType =
  | 'WebResearch'
  | 'DataCollection'
  | 'Files'
  | 'Code'
  | 'Planning'
  | 'Script'
  | 'Free'
  | 'Email'
  | 'Http'
  | 'HttpPolling'
  | 'HttpCallback';
export type AutomationStatus = 'Draft' | 'Active' | 'Paused' | 'Suspended' | 'Archived';
export type PendencyKind = 'Workspace' | 'Secret';
export type WorkspaceKind = 'Folder' | 'Repository';
export type DayOfWeek =
  'Sunday' | 'Monday' | 'Tuesday' | 'Wednesday' | 'Thursday' | 'Friday' | 'Saturday';

export interface DestinationRef {
  kind: DestinationKind;
  id: string;
}

export interface PermissionSet {
  writeFiles: boolean;
  deleteFiles: boolean;
  webAccess: boolean;
  allowedSites: string[];
  allowedCommands: string[];
  allowedMcpServers: string[];
  pushCode: boolean;
}

export interface ReturnField {
  name: string;
  type: ReturnFieldType;
  min?: number | null;
  max?: number | null;
  description?: string | null;
}

export interface RepeatSettings {
  sourceStepKey: string;
  field: string;
  maxItems?: number | null;
  endStepKey?: string | null;
}

export interface Condition {
  kind: ConditionKind;
  status?: StatusConditionValue | null;
  field?: string | null;
  operator?: ConditionOperator | null;
  value?: string | null;
  question?: string | null;
}

export interface LinkTiming {
  delayMinutes?: number | null;
  startAt?: string | null;
}

export type ExpiryAction = 'Expire' | 'Continue';

// Só vale em ligação com aprovação (RN-S26, RN-S28). Ausente: expira e permite 3 prorrogações.
export interface ApprovalPolicy {
  onExpire: ExpiryAction;
  maxExtensions?: number;
}

export interface LinkDocument {
  to: string;
  condition?: Condition | null;
  timing?: LinkTiming | null;
  requiresApproval?: boolean;
  approvalPolicy?: ApprovalPolicy | null;
}

export interface UnrestrictedConfirmation {
  confirmed: boolean;
  stepName: string;
}

// Conta ainda não escolhida: salva como rascunho, mas bloqueia a ativação (o backend usa o Guid vazio).
export const NO_ACCOUNT = '00000000-0000-0000-0000-000000000000';

export type EmailFormat = 'PlainText' | 'Html';

// Só nas etapas do tipo E-mail. A mensagem (texto simples ou HTML escrito na etapa) é a instrução; com modelo, a instrução
// fica vazia e o formato é o do modelo.
export interface StepEmail {
  accountId: string;
  recipients: string[];
  templateId?: string | null;
  subject?: string | null;
  format?: EmailFormat;
}

export type HttpVerb = 'Get' | 'Post' | 'Put' | 'Patch' | 'Delete';
export type HttpBodyKind = 'Json' | 'Text' | 'Form';

export interface HttpPair {
  name: string;
  value: string;
}

// JSON e texto vão em `text`; formulário (x-www-form-urlencoded), em `form`.
export interface HttpBody {
  kind: HttpBodyKind;
  text?: string | null;
  form?: HttpPair[] | null;
}

// Só nas etapas do tipo HTTP (RN-H02). URL vazia salva como rascunho, mas bloqueia a ativação.
export interface StepHttp {
  method: HttpVerb;
  url: string;
  headers: HttpPair[];
  query: HttpPair[];
  body?: HttpBody | null;
  /** Vazio: qualquer 2xx (RN-H06). */
  acceptedStatuses?: number[] | null;
  timeoutSeconds: number;
  verifyTls: boolean;
  storeBody: boolean;
  retryNonIdempotent: boolean;
}

export const emptyHttp = (): StepHttp => ({
  method: 'Get',
  url: '',
  headers: [],
  query: [],
  body: null,
  acceptedStatuses: [],
  timeoutSeconds: 30,
  verifyTls: true,
  storeBody: false,
  retryNonIdempotent: false,
});

export type PollBackoff = 'Fixed' | 'Exponential';
export type PollOnExpire = 'Expire' | 'Continue';

// Só nas etapas do tipo HTTP com polling (RN-H16 a RN-H22): requisição inicial opcional, consulta e condições de término.
// Condições de sucesso valem todas juntas; basta uma de falha. Os campos usam `status`, `cabecalhos.nome` e `corpo.campo`.
export interface StepPolling {
  initial?: StepHttp | null;
  poll: StepHttp;
  success: Condition[];
  failure: Condition[];
  intervalSeconds: number;
  backoff: PollBackoff;
  deadlineMinutes: number;
  maxAttempts: number;
  maxConsecutiveFailures: number;
  onExpire: PollOnExpire;
}

export const POLLING_LIMITS = {
  minIntervalSeconds: 5,
  maxIntervalSeconds: 3600,
  maxDeadlineMinutes: 7 * 24 * 60,
  maxAttempts: 1000,
};

export const emptyPolling = (): StepPolling => ({
  initial: null,
  poll: emptyHttp(),
  success: [],
  failure: [],
  intervalSeconds: 30,
  backoff: 'Fixed',
  deadlineMinutes: 60,
  maxAttempts: 200,
  maxConsecutiveFailures: 5,
  onExpire: 'Expire',
});

export type CallbackOnExpire = 'Expire' | 'Continue';
export type CallbackSenderKind = 'SharedSecret' | 'HmacSha256';

// Validação do remetente do callback (RN-H35): o NOME do segredo no cofre, nunca o valor (RN-P10).
export interface CallbackSender {
  kind: CallbackSenderKind;
  header: string;
  secretName: string;
}

// Só nas etapas do tipo HTTP com callback (RN-H29 a RN-H35): a requisição inicial aceita {callback.url} e {callback.token};
// o serviço chama de volta e o corpo recebido vira o retorno da etapa. A condição de falha usa `corpo.campo`, `cabecalhos.nome` e `query.nome`.
export interface StepCallback {
  request: StepHttp;
  deadlineMinutes: number;
  onExpire: CallbackOnExpire;
  maxExtensions: number;
  failure: Condition[];
  sender?: CallbackSender | null;
  storeBody: boolean;
}

export const CALLBACK_LIMITS = {
  defaultDeadlineMinutes: 24 * 60,
  maxDeadlineMinutes: 30 * 24 * 60,
  defaultMaxExtensions: 3,
  maxExtensions: 10,
};

export const CALLBACK_PATH = '/api/v1/callbacks/';

export const emptyCallback = (): StepCallback => ({
  request: { ...emptyHttp(), method: 'Post' },
  deadlineMinutes: CALLBACK_LIMITS.defaultDeadlineMinutes,
  onExpire: 'Expire',
  maxExtensions: CALLBACK_LIMITS.defaultMaxExtensions,
  failure: [],
  sender: null,
  storeBody: false,
});

export interface StepDocument {
  key: string;
  name: string;
  instruction: string;
  actionType: ActionType;
  id?: string | null;
  modelProfileId?: string | null;
  workspaceId?: string | null;
  permissions?: PermissionSet | null;
  maxDurationMinutes?: number | null;
  maxRetries?: number | null;
  returnFields?: ReturnField[] | null;
  contextFiles?: string[] | null;
  destinationOverride?: DestinationRef | null;
  optional?: boolean;
  repeat?: RepeatSettings | null;
  unrestricted?: boolean;
  unrestrictedConfirmation?: UnrestrictedConfirmation | null;
  links?: LinkDocument[] | null;
  email?: StepEmail | null;
  http?: StepHttp | null;
  polling?: StepPolling | null;
  callback?: StepCallback | null;
}

export interface Schedule {
  type: TriggerType;
  everyMinutes?: number | null;
  windowStart?: string | null;
  windowEnd?: string | null;
  daysOfWeek?: DayOfWeek[] | null;
  times?: string[] | null;
  daysOfMonth?: number[] | null;
  runAtUtc?: string | null;
  cronExpression?: string | null;
  sourceAutomationId?: string | null;
  chainCondition?: Condition | null;
}

export interface TriggerDocument {
  schedule: Schedule;
  id?: string | null;
  startsAtUtc?: string | null;
  endsAtUtc?: string | null;
  maxRuns?: number | null;
  timeZoneId?: string | null;
}

export interface VariableDocument {
  name: string;
  defaultValue?: string | null;
  description?: string | null;
}

export interface EntryColumnDocument {
  state: TaskRunState;
  columnId: string;
}

export interface ItemSourceDocument {
  stepKey: string;
  field: string;
}

export interface SettingsDocument {
  taskCreationMode?: TaskCreationMode | null;
  entryColumns?: EntryColumnDocument[] | null;
  missedRunPolicy?: MissedRunPolicy | null;
  overlapPolicy?: OverlapPolicy | null;
  priority?: AutomationPriority | null;
  approvalDeadlineHours?: number | null;
  maxRunsPerDay?: number | null;
  maxCostPerMonth?: number | null;
  createTaskWhenNoAction?: boolean | null;
  itemSource?: ItemSourceDocument | null;
}

export interface AutomationDocument {
  name: string;
  description?: string | null;
  tags?: string[] | null;
  variables?: VariableDocument[] | null;
  modelProfileId?: string | null;
  destination?: DestinationRef | null;
  settings?: SettingsDocument | null;
  steps?: StepDocument[] | null;
  triggers?: TriggerDocument[] | null;
}
