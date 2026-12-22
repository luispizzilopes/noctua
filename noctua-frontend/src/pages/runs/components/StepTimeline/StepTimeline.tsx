import { Link } from 'react-router-dom';
import { RotateCcw } from 'lucide-react';
import { Button, Chip, Muted, Row, StatusChip } from '../../../../components/common';
import { stepRunStates } from '../../../../data/runStates';
import type { RunResponse } from '../../../../types/run';
import { stepOutputFields } from '../../../../utils/stepOutput';
import {
  formatCost,
  formatDateTime,
  formatDuration,
  formatTokens,
} from '../../../../utils/formatters';
import { Dot, Failure, Item, Output, Timeline } from './StepTimeline.styles';

const TONE_VAR = {
  ok: 'ok',
  err: 'err',
  info: 'info',
  warn: 'warn',
  muted: 'dim',
  violet: 'violet',
  accent: 'accent',
} as const;

interface StepTimelineProps {
  run: RunResponse;
  stepNames: Record<string, string>;
  // Execução terminada: "Reexecutar daqui" em cada etapa; só as do caminho percorrido ficam habilitadas (RN-E12).
  onResume?: (stepKey: string) => void;
  resumable?: ReadonlySet<string>;
}

// Uma linha por tentativa/item de etapa, com retorno, falha, uso e artefatos (RN-E02, RN-E09).
export function StepTimeline({ run, stepNames, onResume, resumable }: StepTimelineProps) {
  if (run.steps.length === 0) return <Muted>Nenhuma etapa executada ainda.</Muted>;

  return (
    <Timeline>
      {run.steps.map((step, index) => {
        const state = stepRunStates[step.state];
        const firstOfStep =
          run.steps.findIndex((other) => other.stepKey === step.stepKey) === index;
        const details = step.details;
        const output = stepOutputFields(step);
        const duration = step.finishedAtUtc
          ? formatDuration(
              new Date(step.finishedAtUtc).getTime() - new Date(step.startedAtUtc).getTime(),
            )
          : null;
        const evaluations = run.evaluations.filter(
          (evaluation) => evaluation.stepRunId === step.id,
        );
        return (
          <Item key={step.id}>
            <Dot $tone={TONE_VAR[state.tone]} />
            <Row $wrap $gap={8}>
              <strong>{stepNames[step.stepKey] ?? step.stepKey}</strong>
              <StatusChip tone={state.tone} label={state.label} />
              {step.itemIndex !== null && <Chip tone="violet">Item {step.itemIndex + 1}</Chip>}
              {step.attempt > 1 && <Chip tone="warn">Tentativa {step.attempt}</Chip>}
              {details?.unrestricted && <Chip tone="err">Sem restrições</Chip>}
              <Muted>
                {formatDateTime(step.startedAtUtc)}
                {duration ? ` · ${duration}` : ''}
              </Muted>
              {onResume && firstOfStep && (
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
              )}
            </Row>
            {step.reusedFromRunId && (
              <Muted>
                Saída reaproveitada da{' '}
                <Link to={`/runs/${step.reusedFromRunId}`}>execução original</Link>, sem chamar o
                Claude.
              </Muted>
            )}
            {details?.effectiveModel && (
              <Muted>
                Modelo {details.effectiveModel}
                {details.switchedFromModel ? ` (trocado de ${details.switchedFromModel})` : ''}
                {details.usage
                  ? ` · ${formatTokens(details.usage.inputTokens)} entrada / ${formatTokens(details.usage.outputTokens)} saída · ${formatCost(details.usage.costUsd)}`
                  : ''}
              </Muted>
            )}
            {step.output?.summary && <Output>{step.output.summary}</Output>}
            {output && <Output>{output}</Output>}
            {step.failure && (
              <Failure>
                {step.failure.message}
                {step.failure.retryAfterUtc
                  ? ` · nova tentativa ${formatDateTime(step.failure.retryAfterUtc)}`
                  : ''}
              </Failure>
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
            {details?.artifacts &&
              (details.artifacts.pullRequestUrl ||
                details.artifacts.branch ||
                details.artifacts.files.length > 0 ||
                details.artifacts.links.length > 0) && (
                <Muted>
                  {details.artifacts.pullRequestUrl && (
                    <>
                      PR:{' '}
                      <a href={details.artifacts.pullRequestUrl} target="_blank" rel="noreferrer">
                        {details.artifacts.pullRequestUrl}
                      </a>{' '}
                    </>
                  )}
                  {details.artifacts.branch && <>Branch {details.artifacts.branch} </>}
                  {details.artifacts.files.length > 0 && (
                    <>Arquivos: {details.artifacts.files.join(', ')}</>
                  )}
                </Muted>
              )}
            {evaluations.map((evaluation) => (
              <Muted key={evaluation.linkIndex}>
                Condição {evaluation.linkIndex + 1}: {evaluation.result ? 'verdadeira' : 'falsa'}
                {evaluation.reason ? ` — ${evaluation.reason}` : ''}
              </Muted>
            ))}
          </Item>
        );
      })}
    </Timeline>
  );
}
