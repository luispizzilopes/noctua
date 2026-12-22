import { useEffect, useState } from 'react';
import { RefreshCw } from 'lucide-react';
import { Button, Chip, FormError, type Tone } from '../../../../components/common';
import type {
  PollAttemptResponse,
  PollAttemptResult,
  RunResponse,
  StepRunResponse,
} from '../../../../types/run';
import { formatDateTime } from '../../../../utils/formatters';
import { Attempts, Facts, Head, Panel } from './PollPanel.styles';

interface PollPanelProps {
  run: RunResponse;
  stepNames: Record<string, string>;
  /** Pede a próxima consulta já ("Consultar agora", RN-H25). */
  onPollNow: (stepRunId: string) => void;
  polling?: boolean;
  error?: string | null;
}

const RESULT: Record<PollAttemptResult, { label: string; tone: Tone }> = {
  NoDecision: { label: 'sem decisão', tone: 'muted' },
  Success: { label: 'sucesso', tone: 'ok' },
  Failure: { label: 'falha', tone: 'err' },
  Error: { label: 'erro', tone: 'warn' },
};

// mm:ss (ou h:mm:ss) até o instante; 00:00 quando já passou.
export function formatCountdown(ms: number): string {
  const total = Math.max(0, Math.ceil(ms / 1000));
  const hours = Math.floor(total / 3600);
  const minutes = Math.floor((total % 3600) / 60);
  const seconds = total % 60;
  const pad = (value: number) => String(value).padStart(2, '0');
  return hours > 0 ? `${hours}:${pad(minutes)}:${pad(seconds)}` : `${pad(minutes)}:${pad(seconds)}`;
}

function useSecondTick(active: boolean) {
  const [now, setNow] = useState(() => Date.now());
  useEffect(() => {
    if (!active) return undefined;
    const id = window.setInterval(() => setNow(Date.now()), 1000);
    return () => window.clearInterval(id);
  }, [active]);
  return now;
}

// A espera de uma etapa de polling: motivo "consultando", próxima consulta com contagem regressiva, prazo restante e a lista
// das consultas, que cresce ao vivo (RN-H23 a RN-H25). A execução fica Aguardando entre uma consulta e outra, sem ocupar vaga.
export function PollPanel({ run, stepNames, onPollNow, polling = false, error }: PollPanelProps) {
  const pollSteps = run.steps.filter((step) => step.poll);
  const waiting = run.state === 'Waiting' && run.waitReason === 'Polling';
  const now = useSecondTick(waiting);

  if (pollSteps.length === 0) return null;

  return (
    <>
      {pollSteps.map((step) => (
        <StepPoll
          key={step.id}
          run={run}
          step={step}
          name={stepNames[step.stepKey] ?? step.stepKey}
          attempts={(run.pollAttempts ?? []).filter((a) => a.stepRunId === step.id)}
          active={waiting && step.state === 'Running'}
          now={now}
          onPollNow={onPollNow}
          polling={polling}
          error={error}
        />
      ))}
    </>
  );
}

interface StepPollProps {
  run: RunResponse;
  step: StepRunResponse;
  name: string;
  attempts: PollAttemptResponse[];
  active: boolean;
  now: number;
  onPollNow: (stepRunId: string) => void;
  polling: boolean;
  error?: string | null;
}

function StepPoll({ step, name, attempts, active, now, onPollNow, polling, error }: StepPollProps) {
  const poll = step.poll!;
  const next = poll.nextPollAtUtc ? new Date(poll.nextPollAtUtc).getTime() : null;
  const deadline = poll.deadlineAtUtc ? new Date(poll.deadlineAtUtc).getTime() : null;
  const sorted = [...attempts].sort((a, b) => a.number - b.number);

  return (
    <Panel aria-label={`Consultas de ${name}`}>
      <Head>
        <strong>{name}</strong>
        {active && <Chip tone="info">Aguardando · consultando</Chip>}
        <Chip>{poll.attempts} consulta(s)</Chip>
        {active && (
          <Button
            size="sm"
            onClick={() => onPollNow(step.id)}
            disabled={poll.inFlight || polling}
            title={poll.inFlight ? 'Há uma consulta em andamento.' : undefined}
          >
            <RefreshCw size={13} /> Consultar agora
          </Button>
        )}
      </Head>

      {active && (
        <Facts>
          <div>
            <dt>Próxima consulta</dt>
            <dd>
              {poll.inFlight
                ? 'em andamento…'
                : next
                  ? `em ${formatCountdown(next - now)} (${formatDateTime(poll.nextPollAtUtc)})`
                  : '—'}
            </dd>
          </div>
          <div>
            <dt>Prazo restante</dt>
            <dd>{deadline ? formatCountdown(deadline - now) : '—'}</dd>
          </div>
          <div>
            <dt>Falhas consecutivas</dt>
            <dd>{poll.consecutiveFailures}</dd>
          </div>
        </Facts>
      )}
      {error && <FormError message={error} />}

      {poll.attemptsPruned > 0 && (
        <p>
          {poll.attemptsPruned}{' '}
          {poll.attemptsPruned === 1 ? 'consulta anterior' : 'consultas anteriores'}
        </p>
      )}
      {sorted.length > 0 && (
        <Attempts aria-label={`Lista de consultas de ${name}`}>
          {sorted.map((attempt) => (
            <li key={attempt.id}>
              <span>#{attempt.number}</span>
              <span>{formatDateTime(attempt.startedAtUtc)}</span>
              <span>{attempt.httpStatus ?? '—'}</span>
              <span>
                <Chip tone={RESULT[attempt.result].tone}>{RESULT[attempt.result].label}</Chip>
                {attempt.manual && <Chip tone="violet">manual</Chip>}
              </span>
              <span>
                {attempt.durationMs} ms {attempt.summary ? `· ${attempt.summary}` : ''}
              </span>
            </li>
          ))}
        </Attempts>
      )}
    </Panel>
  );
}
