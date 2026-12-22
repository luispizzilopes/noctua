import { useMemo, useState } from 'react';
import { Link } from 'react-router-dom';
import {
  Ban,
  CheckCircle2,
  ChevronDown,
  ChevronRight,
  Loader2,
  MinusCircle,
  RotateCcw,
  XCircle,
  type LucideIcon,
} from 'lucide-react';
import { Button, Muted } from '../../../../components/common';
import { stepRunStates } from '../../../../data/runStates';
import type { RunResponse, StepRunResponse, StepRunState } from '../../../../types/run';
import { formatDateTime, formatDuration, formatTokens } from '../../../../utils/formatters';
import { stepOutputFields } from '../../../../utils/stepOutput';
import { Failure, Output } from '../StepTimeline/StepTimeline.styles';
import {
  Bar,
  Card,
  Detail,
  Facts,
  Fill,
  Head,
  Line,
  List,
  Node,
  Outcome,
  Spread,
  Stat,
  Stats,
  Step,
  Summary,
  Tag,
  Time,
  Wrap,
} from './StepTimelineSimple.styles';

const ICONS: Record<StepRunState, LucideIcon> = {
  Succeeded: CheckCircle2,
  Failed: XCircle,
  Running: Loader2,
  NothingFound: MinusCircle,
  Cancelled: Ban,
  Reused: RotateCcw,
};

const TONE_VAR = {
  ok: 'ok',
  err: 'err',
  info: 'info',
  warn: 'warn',
  muted: 'dim',
  violet: 'muted',
  accent: 'accent',
} as const;

const durationMs = (step: StepRunResponse, now: number) =>
  (step.finishedAtUtc ? new Date(step.finishedAtUtc).getTime() : now) -
  new Date(step.startedAtUtc).getTime();

// Falhas e etapas em andamento já abrem; o resto fica recolhido até a pessoa querer os detalhes.
const opensByDefault = (step: StepRunResponse) =>
  step.state === 'Failed' || step.state === 'Running';

interface StepTimelineSimpleProps {
  run: RunResponse;
  stepNames: Record<string, string>;
  // Execução terminada: "Reexecutar daqui" em cada etapa; só as do caminho percorrido ficam habilitadas (RN-E12).
  onResume?: (stepKey: string) => void;
  resumable?: ReadonlySet<string>;
}

// Versão enxuta da linha do tempo: um cartão por etapa, com o essencial à vista e o restante a um clique.
export function StepTimelineSimple({
  run,
  stepNames,
  onResume,
  resumable,
}: StepTimelineSimpleProps) {
  const [overrides, setOverrides] = useState<Record<string, boolean>>({});
  const now = Date.now();

  const stats = useMemo(() => {
    const total = { done: 0, failed: 0, running: 0, tokens: 0, hasUsage: false };
    for (const step of run.steps) {
      if (step.state === 'Failed') total.failed += 1;
      else if (step.state === 'Running') total.running += 1;
      else total.done += 1;
      const usage = step.details?.usage;
      if (usage) {
        total.hasUsage = true;
        total.tokens += usage.inputTokens + usage.outputTokens;
      }
    }
    return total;
  }, [run.steps]);

  if (run.steps.length === 0) return <Muted>Nenhuma etapa executada ainda.</Muted>;

  const longest = Math.max(...run.steps.map((step) => durationMs(step, now)), 1);
  const isOpen = (step: StepRunResponse) => overrides[step.id] ?? opensByDefault(step);
  const allOpen = run.steps.every(isOpen);

  function toggle(step: StepRunResponse) {
    setOverrides((current) => ({ ...current, [step.id]: !isOpen(step) }));
  }

  function setAll(open: boolean) {
    setOverrides(Object.fromEntries(run.steps.map((step) => [step.id, open])));
  }

  return (
    <Wrap>
      <Stats>
        <Stat>
          <span>Etapas</span>
          <strong>{run.steps.length}</strong>
        </Stat>
        {stats.hasUsage && (
          <Stat>
            <span>Tokens</span>
            <strong>{formatTokens(stats.tokens)}</strong>
          </Stat>
        )}
        <Outcome>
          {stats.done > 0 && (
            <Tag>
              {stats.done} {stats.done === 1 ? 'concluída' : 'concluídas'}
            </Tag>
          )}
          {stats.running > 0 && <Tag>{stats.running} em andamento</Tag>}
          {stats.failed > 0 && (
            <Tag>
              {stats.failed} {stats.failed === 1 ? 'falha' : 'falhas'}
            </Tag>
          )}
        </Outcome>
        <Spread>
          <Button size="sm" onClick={() => setAll(!allOpen)}>
            {allOpen ? 'Recolher tudo' : 'Expandir tudo'}
          </Button>
        </Spread>
      </Stats>

      <List>
        {run.steps.map((step, index) => {
          const firstOfStep =
            run.steps.findIndex((other) => other.stepKey === step.stepKey) === index;
          const state = stepRunStates[step.state];
          const tone = TONE_VAR[state.tone];
          const Icon = ICONS[step.state];
          const open = isOpen(step);
          const elapsed = durationMs(step, now);
          const output = stepOutputFields(step);
          const details = step.details;
          const evaluations = run.evaluations.filter(
            (evaluation) => evaluation.stepRunId === step.id,
          );
          const headline = step.failure?.message ?? step.output?.summary ?? null;
          const artifacts = details?.artifacts;
          const hasArtifacts =
            artifacts &&
            (artifacts.pullRequestUrl ||
              artifacts.branch ||
              artifacts.files.length > 0 ||
              artifacts.links.length > 0);
          const name = stepNames[step.stepKey] ?? step.stepKey;

          return (
            <Step key={step.id}>
              <Node $tone={tone} $running={step.state === 'Running'} title={state.label}>
                <Icon
                  size={17}
                  aria-hidden="true"
                  className={step.state === 'Running' ? 'spin' : undefined}
                />
              </Node>
              <Card $failed={step.state === 'Failed'}>
                <Head type="button" aria-expanded={open} onClick={() => toggle(step)}>
                  <Line>
                    <strong>{name}</strong>
                    {step.itemIndex !== null && <Tag>Item {step.itemIndex + 1}</Tag>}
                    {step.attempt > 1 && <Tag>Tentativa {step.attempt}</Tag>}
                    {details?.unrestricted && <Tag>Sem restrições</Tag>}
                    <Time>{formatDuration(elapsed)}</Time>
                    {open ? (
                      <ChevronDown size={16} aria-hidden="true" />
                    ) : (
                      <ChevronRight size={16} aria-hidden="true" />
                    )}
                  </Line>
                  <Summary $muted={!headline} $error={Boolean(step.failure)}>
                    {headline ?? state.label}
                  </Summary>
                  {step.finishedAtUtc && (
                    <Bar aria-hidden="true">
                      <Fill
                        $percent={Math.max(4, Math.round((elapsed / longest) * 100))}
                        $tone={tone}
                      />
                    </Bar>
                  )}
                </Head>

                {open && (
                  <Detail>
                    <Facts>
                      <Tag>{state.label}</Tag>
                      <Tag>Início {formatDateTime(step.startedAtUtc)}</Tag>
                      {details?.effectiveModel && (
                        <Tag>
                          Modelo {details.effectiveModel}
                          {details.switchedFromModel
                            ? ` (trocado de ${details.switchedFromModel})`
                            : ''}
                        </Tag>
                      )}
                      {details?.usage && (
                        <Tag>
                          {formatTokens(details.usage.inputTokens)} entrada /{' '}
                          {formatTokens(details.usage.outputTokens)} saída
                        </Tag>
                      )}
                    </Facts>
                    {step.reusedFromRunId && (
                      <Muted>
                        Saída reaproveitada da{' '}
                        <Link to={`/runs/${step.reusedFromRunId}`}>execução original</Link>, sem
                        chamar o Claude.
                      </Muted>
                    )}
                    {step.output?.summary && step.failure && <Output>{step.output.summary}</Output>}
                    {output && <Output>{output}</Output>}
                    {step.failure?.retryAfterUtc && (
                      <Muted>Nova tentativa {formatDateTime(step.failure.retryAfterUtc)}</Muted>
                    )}
                    {details?.warning && <Muted>{details.warning}</Muted>}
                    {details?.blockedActions && details.blockedActions.length > 0 && (
                      <Failure>
                        Ações bloqueadas por permissão:{' '}
                        {details.blockedActions
                          .map((a) => `${a.tool}${a.target ? ` ${a.target}` : ''}`)
                          .join('; ')}
                      </Failure>
                    )}
                    {hasArtifacts && artifacts && (
                      <Muted>
                        {artifacts.pullRequestUrl && (
                          <>
                            PR:{' '}
                            <a href={artifacts.pullRequestUrl} target="_blank" rel="noreferrer">
                              {artifacts.pullRequestUrl}
                            </a>{' '}
                          </>
                        )}
                        {artifacts.branch && <>Branch {artifacts.branch} </>}
                        {artifacts.files.length > 0 && <>Arquivos: {artifacts.files.join(', ')}</>}
                      </Muted>
                    )}
                    {evaluations.map((evaluation) => (
                      <Muted key={evaluation.linkIndex}>
                        Condição {evaluation.linkIndex + 1}:{' '}
                        {evaluation.result ? 'verdadeira' : 'falsa'}
                        {evaluation.reason ? ` — ${evaluation.reason}` : ''}
                      </Muted>
                    ))}
                    {onResume && firstOfStep && (
                      <Facts>
                        <Button
                          size="sm"
                          disabled={!resumable?.has(step.stepKey)}
                          title={
                            resumable?.has(step.stepKey)
                              ? 'Reexecutar a partir desta etapa, reaproveitando as anteriores'
                              : 'Esta etapa não pode ser ponto de partida'
                          }
                          onClick={() => onResume(step.stepKey)}
                        >
                          <RotateCcw size={13} /> Reexecutar daqui
                        </Button>
                      </Facts>
                    )}
                  </Detail>
                )}
              </Card>
            </Step>
          );
        })}
      </List>
    </Wrap>
  );
}
