import { Chip, Muted, Row, StatusChip } from '../../../../components/common';
import { stepRunStates } from '../../../../data/runStates';
import type { RunResponse, StepRunResponse } from '../../../../types/run';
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

function fields(step: StepRunResponse): string | null {
  const json = step.output?.fieldsJson;
  if (!json || json === '{}') return null;
  try {
    return JSON.stringify(JSON.parse(json), null, 2);
  } catch {
    return json;
  }
}

interface StepTimelineProps {
  run: RunResponse;
  stepNames: Record<string, string>;
}

// Uma linha por tentativa/item de etapa, com retorno, falha, uso e artefatos (RN-E02, RN-E09).
export function StepTimeline({ run, stepNames }: StepTimelineProps) {
  if (run.steps.length === 0) return <Muted>Nenhuma etapa executada ainda.</Muted>;

  return (
    <Timeline>
      {run.steps.map((step) => {
        const state = stepRunStates[step.state];
        const details = step.details;
        const output = fields(step);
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
            </Row>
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
