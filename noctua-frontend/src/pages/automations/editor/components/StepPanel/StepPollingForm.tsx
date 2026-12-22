import { Timer, TriangleAlert } from 'lucide-react';
import {
  Button,
  Callout,
  Input,
  Muted,
  Row,
  Select,
  Stack,
  Toggle,
} from '../../../../../components/common';
import {
  emptyHttp,
  emptyPolling,
  POLLING_LIMITS,
  type Condition,
  type PollBackoff,
  type PollOnExpire,
  type StepDocument,
  type StepPolling,
  type VariableDocument,
} from '../../../../../types/automation';
import { PollConditionsEditor } from './PollConditionsEditor';
import { StepHttpForm } from './StepHttpForm';
import { ErrorItems, InsertRow, LimitsGrid } from './StepHttpForm.styles';

interface StepPollingFormProps {
  step: StepDocument;
  steps: StepDocument[];
  variables: VariableDocument[];
  /** Erros da última gravação desta etapa por caminho ("polling.intervalSeconds", "polling.poll.url"…). */
  errors?: Record<string, string>;
  /** Máximo de itens da repetição em que a etapa está, para o aviso do prazo total (RN-H27). */
  maxRepeatItems?: number;
  onChange: (patch: Partial<StepDocument>) => void;
}

const BACKOFFS: { value: PollBackoff; label: string }[] = [
  { value: 'Fixed', label: 'Fixo' },
  { value: 'Exponential', label: 'Exponencial (×2, teto de 10 min)' },
];

const ON_EXPIRE: { value: PollOnExpire; label: string }[] = [
  { value: 'Expire', label: 'Expirar a execução' },
  { value: 'Continue', label: 'Seguir com "sem resposta"' },
];

const INITIAL_FIELDS = ['status', 'cabecalhos.nome', 'corpo.campo'];

const usesInitialResponse = (texts: string[]) =>
  texts.some((text) => text.includes('{requisicao.'));

const requestTexts = (http: StepPolling['poll']): string[] => [
  http.url,
  ...http.query.flatMap((pair) => [pair.name, pair.value]),
  ...http.headers.flatMap((pair) => [pair.name, pair.value]),
  http.body?.text ?? '',
  ...(http.body?.form ?? []).flatMap((pair) => [pair.name, pair.value]),
];

// Texto do prazo total quando a etapa repete por item: o polling é item a item, então o pior caso é itens × prazo (RN-H27).
export function describeTotalDeadline(minutes: number, items: number): string {
  const total = minutes * items;
  const days = Math.floor(total / 1440);
  const hours = Math.floor((total % 1440) / 60);
  const rest = total % 60;
  const parts = [
    days > 0 ? `${days} ${days === 1 ? 'dia' : 'dias'}` : null,
    hours > 0 ? `${hours} h` : null,
    rest > 0 ? `${rest} min` : null,
  ].filter(Boolean);
  return parts.join(' ') || '0 min';
}

// A etapa HTTP com polling não chama o Claude: envia a requisição inicial (opcional) uma vez e consulta o endpoint de status
// até uma condição de sucesso ou de falha (RN-H16 a RN-H22). Entre as consultas a execução fica Aguardando, sem ocupar vaga.
export function StepPollingForm({
  step,
  steps,
  variables,
  errors = {},
  maxRepeatItems,
  onChange,
}: StepPollingFormProps) {
  const polling: StepPolling = step.polling ?? emptyPolling();
  const set = (patch: Partial<StepPolling>) => onChange({ polling: { ...polling, ...patch } });

  const hasInitial = !!polling.initial;
  const pollTexts = requestTexts(polling.poll);
  const usesRequest = usesInitialResponse(pollTexts);
  const interval = polling.intervalSeconds;
  const deadline = polling.deadlineMinutes;

  const numberField = (
    key: 'intervalSeconds' | 'deadlineMinutes' | 'maxAttempts' | 'maxConsecutiveFailures',
    value: string,
  ) => set({ [key]: value === '' ? 0 : Number(value) } as Partial<StepPolling>);

  const claimed = new Set([
    'polling.intervalSeconds',
    'polling.deadlineMinutes',
    'polling.maxAttempts',
    'polling.maxConsecutiveFailures',
    'polling.backoff',
    'polling.onExpire',
  ]);
  const others = Object.entries(errors).filter(
    ([path]) =>
      (path === 'polling' ||
        path.startsWith('polling.success') ||
        path.startsWith('polling.failure')) &&
      !claimed.has(path),
  );

  // Valores digitados que a API ainda recusaria (mínimo de 5 s, máximo de 7 dias...) aparecem já no campo; o erro da API vence.
  const intervalError =
    errors['polling.intervalSeconds'] ??
    (interval !== 0 && interval < POLLING_LIMITS.minIntervalSeconds
      ? `O intervalo mínimo é de ${POLLING_LIMITS.minIntervalSeconds} segundos.`
      : interval > POLLING_LIMITS.maxIntervalSeconds
        ? 'O intervalo máximo é de 1 hora.'
        : undefined);
  const deadlineError =
    errors['polling.deadlineMinutes'] ??
    (deadline > POLLING_LIMITS.maxDeadlineMinutes ? 'O prazo máximo é de 7 dias.' : undefined);
  const attemptsError =
    errors['polling.maxAttempts'] ??
    (polling.maxAttempts > POLLING_LIMITS.maxAttempts
      ? `O máximo de consultas é ${POLLING_LIMITS.maxAttempts}.`
      : undefined);

  function insertIntoPoll(reference: string) {
    set({ poll: { ...polling.poll, url: `${polling.poll.url}${reference}` } });
  }

  return (
    <Stack $gap={14}>
      <Muted>
        A etapa não chama o Claude. Envia a requisição inicial uma única vez e, depois, repete a
        consulta até uma condição de sucesso ou de falha ser verdadeira (RN-H16). Entre as consultas
        a execução fica Aguardando e não ocupa vaga.
      </Muted>

      {others.length > 0 && (
        <ErrorItems role="alert">
          {others.map(([path, message]) => (
            <li key={path}>{message}</li>
          ))}
        </ErrorItems>
      )}

      <Stack $gap={8}>
        <Row>
          <Toggle
            label="Requisição inicial"
            checked={hasInitial}
            onChange={(on) => set({ initial: on ? (polling.initial ?? emptyHttp()) : null })}
          />
          Enviar uma requisição inicial (opcional)
        </Row>
        {hasInitial ? (
          <>
            <strong>Requisição inicial</strong>
            <StepHttpForm
              step={step}
              steps={steps}
              variables={variables}
              errors={errors}
              onChange={onChange}
              value={polling.initial!}
              onValueChange={(initial) => set({ initial })}
              path="polling.initial"
              withPreview={false}
            />
          </>
        ) : (
          <Muted>
            Sem requisição inicial, a primeira consulta sai na hora e{' '}
            <code>{'{requisicao.*}'}</code> não existe.
          </Muted>
        )}
      </Stack>

      <Stack $gap={8}>
        <strong>Consulta</strong>
        <StepHttpForm
          step={step}
          steps={steps}
          variables={variables}
          errors={errors}
          onChange={onChange}
          value={polling.poll}
          onValueChange={(poll) => set({ poll })}
          path="polling.poll"
          withPreview={false}
        />

        {usesRequest && !hasInitial && (
          <Callout
            icon={TriangleAlert}
            title="A consulta usa {requisicao.*} sem requisição inicial"
          >
            Defina a requisição inicial ou tire o marcador da consulta: ao salvar, a API recusa essa
            combinação.
          </Callout>
        )}
        {hasInitial && (
          <Stack $gap={6}>
            <Muted>
              A resposta da requisição inicial só vale na consulta (não entra no retorno da etapa).
              Insira um campo dela na URL:
            </Muted>
            <InsertRow>
              {INITIAL_FIELDS.map((field) => {
                const reference = `{requisicao.${field}}`;
                return (
                  <Button
                    key={field}
                    size="sm"
                    aria-label={`Inserir ${reference} na URL da consulta`}
                    onClick={() => insertIntoPoll(reference)}
                  >
                    {reference}
                  </Button>
                );
              })}
            </InsertRow>
          </Stack>
        )}
      </Stack>

      <Stack $gap={8}>
        <strong>Condições de sucesso (todas)</strong>
        <PollConditionsEditor
          noun="Condição de sucesso"
          conditions={polling.success}
          errors={errors}
          path="polling.success"
          onChange={(success: Condition[]) => set({ success })}
        />
        {polling.success.length === 0 && (
          <Muted>A condição de sucesso é obrigatória para ativar a automação.</Muted>
        )}
      </Stack>

      <Stack $gap={8}>
        <strong>Condições de falha (qualquer uma, opcional)</strong>
        <PollConditionsEditor
          noun="Condição de falha"
          conditions={polling.failure}
          errors={errors}
          path="polling.failure"
          valuePlaceholder="failed"
          onChange={(failure: Condition[]) => set({ failure })}
        />
        <Muted>
          Use <code>status</code>, <code>cabecalhos.nome</code> ou <code>corpo.campo</code>. A falha
          vence o sucesso quando as duas valem; campo ausente na resposta deixa a condição falsa
          (RN-H19).
        </Muted>
      </Stack>

      <LimitsGrid>
        <Input
          label="Intervalo (s)"
          type="number"
          min={POLLING_LIMITS.minIntervalSeconds}
          value={interval || ''}
          error={intervalError}
          onChange={(event) => numberField('intervalSeconds', event.target.value)}
          hint="Padrão 30 s; mínimo 5 s; máximo 1 h. Conta do fim da consulta anterior (RN-H20)."
        />
        <Select
          label="Backoff"
          value={polling.backoff}
          options={BACKOFFS}
          error={errors['polling.backoff']}
          onChange={(event) => set({ backoff: event.target.value as PollBackoff })}
        />
        <Input
          label="Prazo total (min)"
          type="number"
          min={1}
          value={deadline || ''}
          error={deadlineError}
          onChange={(event) => numberField('deadlineMinutes', event.target.value)}
          hint="Padrão 60 min; máximo 7 dias (RN-H21)."
        />
        <Input
          label="Máximo de consultas"
          type="number"
          min={1}
          value={polling.maxAttempts || ''}
          error={attemptsError}
          onChange={(event) => numberField('maxAttempts', event.target.value)}
          hint="Padrão 200; máximo 1000."
        />
        <Input
          label="Falhas consecutivas toleradas"
          type="number"
          min={1}
          value={polling.maxConsecutiveFailures || ''}
          error={errors['polling.maxConsecutiveFailures']}
          onChange={(event) => numberField('maxConsecutiveFailures', event.target.value)}
          hint="Rede, timeout, 5xx e 429. Ao estourar, a etapa falha de vez (RN-H22)."
        />
        <Select
          label="Ao vencer o prazo ou o máximo"
          value={polling.onExpire}
          options={ON_EXPIRE}
          error={errors['polling.onExpire']}
          onChange={(event) => set({ onExpire: event.target.value as PollOnExpire })}
        />
      </LimitsGrid>

      {step.repeat && deadline > 0 && (
        <Callout icon={Timer} title="Prazo total da repetição">
          {maxRepeatItems
            ? `Com até ${maxRepeatItems} itens em sequência, a execução pode esperar até ${describeTotalDeadline(deadline, maxRepeatItems)} (itens × prazo).`
            : `O polling é feito item a item, em sequência: a execução pode esperar até itens × ${describeTotalDeadline(deadline, 1)}.`}
        </Callout>
      )}
    </Stack>
  );
}
