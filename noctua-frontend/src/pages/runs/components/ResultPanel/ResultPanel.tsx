import { Link2 } from 'lucide-react';
import {
  Card,
  Chip,
  FormError,
  ListItem,
  Loading,
  Muted,
  Row,
  Stack,
} from '../../../../components/common';
import { useRunResult } from '../../../../hooks/useRuns';
import type { RunResponse } from '../../../../types/run';
import { formatCost, formatDuration, formatTokens } from '../../../../utils/formatters';

const ARTIFACT_LABEL = {
  File: 'Arquivo',
  Link: 'Link',
  Branch: 'Branch',
  PullRequest: 'PR',
} as const;

const isUrl = (value: string) => /^https?:\/\//i.test(value);

// Resultado final da execução: artefatos, consumo, ações bloqueadas e itens não processados (RN-E02).
export function ResultPanel({ run }: { run: RunResponse }) {
  const final = run.finishedAtUtc !== null;
  const { result, loading, error } = useRunResult(run.id, final ? run.state : undefined);

  if (!final) return <Muted>O resultado final aparece quando a execução termina.</Muted>;
  if (loading) return <Loading />;
  if (error) return <FormError message={error} />;
  if (!result) return null;

  return (
    <Stack>
      <Card title="Resumo">
        <Row $wrap>
          <Chip>Duração {formatDuration(result.durationMs)}</Chip>
          {result.models.map((model) => (
            <Chip key={model} tone="info">
              {model}
            </Chip>
          ))}
          {result.usage && (
            <Chip>
              {formatTokens(result.usage.inputTokens)} entrada /{' '}
              {formatTokens(result.usage.outputTokens)} saída · {formatCost(result.usage.costUsd)}
            </Chip>
          )}
          {result.isTest && <Chip tone="violet">Execução de teste</Chip>}
        </Row>
        {result.reason && <Muted>{result.reason}</Muted>}
      </Card>

      {result.artifacts.length > 0 && (
        <Card title="Artefatos">
          {result.artifacts.map((artifact, index) => (
            <ListItem key={`${artifact.target}-${index}`}>
              <Link2 size={14} aria-hidden="true" />
              <Chip>{ARTIFACT_LABEL[artifact.kind]}</Chip>
              {isUrl(artifact.target) ? (
                <a href={artifact.target} target="_blank" rel="noreferrer">
                  {artifact.label || artifact.target}
                </a>
              ) : (
                <code>{artifact.label || artifact.target}</code>
              )}
              <Muted>{artifact.stepKey}</Muted>
            </ListItem>
          ))}
        </Card>
      )}

      {run.partialChanges.length > 0 && (
        <Card title="Alterações parciais">
          <Muted>
            O que já tinha sido feito antes de a execução terminar (não é desfeito, RN-E04).
          </Muted>
          <ul>
            {run.partialChanges.map((change) => (
              <li key={change}>
                <code>{change}</code>
              </li>
            ))}
          </ul>
        </Card>
      )}

      {result.blockedActions.length > 0 && (
        <Card title="Ações bloqueadas por permissão">
          {result.blockedActions.map((action, index) => (
            <ListItem key={index}>
              <Chip tone="warn">{action.stepKey}</Chip>
              <code>
                {action.tool}
                {action.target ? ` ${action.target}` : ''}
              </code>
            </ListItem>
          ))}
        </Card>
      )}

      {result.unprocessedItems.length > 0 && (
        <Card title="Itens não processados">
          {result.unprocessedItems.map((item) => (
            <ListItem key={`${item.stepKey}-${item.index}`}>
              <Chip>{item.stepKey}</Chip>
              {item.value}
            </ListItem>
          ))}
        </Card>
      )}

      {result.warnings.map((warning) => (
        <Muted key={warning}>{warning}</Muted>
      ))}
    </Stack>
  );
}
