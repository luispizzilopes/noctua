import { useState } from 'react';
import { Check, Clock, X } from 'lucide-react';
import {
  Button,
  Chip,
  FormError,
  Muted,
  Row,
  Stack,
  Textarea,
} from '../../../../components/common';
import type { ApprovalResponse, ApprovalReviewResponse, RunResponse } from '../../../../types/run';
import { formatDateTime, formatRelative } from '../../../../utils/formatters';
import { Effects, Panel } from './ApprovalPanel.styles';

const EXTENSIONS = [
  { label: '+1 h', minutes: 60 },
  { label: '+24 h', minutes: 24 * 60 },
];

interface ApprovalPanelProps {
  run: RunResponse;
  approval: ApprovalResponse;
  stepNames: Record<string, string>;
  review: ApprovalReviewResponse | null;
  approving: boolean;
  error: string | null;
  extending: boolean;
  extendError: string | null;
  onApprove: (editedSummary: string | null) => void;
  onReject: () => void;
  onExtend: (minutes: number) => void;
}

// Aprovação pendente: o usuário pode editar o resumo da etapa anterior antes de aprovar (RN-S08).
export function ApprovalPanel({
  run,
  approval,
  stepNames,
  review,
  approving,
  error,
  extending,
  extendError,
  onApprove,
  onReject,
  onExtend,
}: ApprovalPanelProps) {
  const output = run.steps.find((step) => step.id === approval.stepRunId)?.output;
  const original = output?.summary ?? '';
  const [summary, setSummary] = useState(original);
  const edited = summary !== original;
  const name = (key: string) => stepNames[key] ?? key;
  const limitReached = approval.extensionCount >= approval.maxExtensions;

  return (
    <Panel>
      <strong>Aprovação pendente</strong>
      <Muted>
        Depois de <b>{name(approval.sourceStepKey)}</b>, a execução segue para{' '}
        <b>{name(approval.nextStepKey)}</b> se você aprovar. Expira{' '}
        {formatRelative(approval.expiresAtUtc)} ({formatDateTime(approval.expiresAtUtc)}).{' '}
        {approval.onExpire === 'Continue'
          ? 'Sem resposta no prazo, a execução segue sozinha (RN-S26).'
          : 'Sem resposta no prazo, a execução termina como expirada (RN-S09).'}
      </Muted>
      {review && <ReviewEffects review={review} />}
      <Row $wrap>
        {EXTENSIONS.map((extension) => (
          <Button
            key={extension.minutes}
            size="sm"
            disabled={extending || limitReached}
            onClick={() => onExtend(extension.minutes)}
          >
            <Clock size={13} /> Prorrogar {extension.label}
          </Button>
        ))}
        <Muted>
          Prorrogações: {approval.extensionCount} de {approval.maxExtensions}
        </Muted>
      </Row>
      <FormError message={extendError} />
      {output && (
        <Stack $gap={6}>
          <Textarea
            label="Saída da etapa anterior (editável)"
            value={summary}
            onChange={(event) => setSummary(event.target.value)}
          />
          {edited && (
            <Muted>O resumo editado substitui a saída original para as próximas etapas.</Muted>
          )}
        </Stack>
      )}
      <FormError message={error} />
      <Row $wrap>
        <Button variant="ok" loading={approving} onClick={() => onApprove(edited ? summary : null)}>
          <Check size={14} /> Aprovar
        </Button>
        <Button variant="danger" onClick={onReject}>
          <X size={14} /> Rejeitar
        </Button>
      </Row>
    </Panel>
  );
}

// O que o usuário libera ao aprovar: permissões, comandos, sites e onde a próxima etapa roda (RN-S29).
function ReviewEffects({ review }: { review: ApprovalReviewResponse }) {
  const { permissions } = review;
  return (
    <Effects aria-label="O que a próxima etapa poderá fazer">
      <strong>O que {review.nextStepName} poderá fazer</strong>
      <Row $wrap>
        {review.unrestricted && <Chip tone="err">Sem restrições</Chip>}
        <Chip tone="muted">Lê arquivos</Chip>
        {permissions.writeFiles && <Chip tone="warn">Escreve arquivos</Chip>}
        {permissions.deleteFiles && <Chip tone="err">Apaga arquivos</Chip>}
        {permissions.webAccess && <Chip tone="info">Acessa a web</Chip>}
        {permissions.pushCode && <Chip tone="warn">Envia código e abre PR</Chip>}
        {review.repeatsPerItem && <Chip tone="muted">Repete para cada item</Chip>}
        {!review.externalEffect && <Chip tone="ok">Sem efeito externo</Chip>}
      </Row>
      {permissions.allowedCommands.length > 0 && (
        <Muted>Comandos: {permissions.allowedCommands.join(', ')}</Muted>
      )}
      {permissions.webAccess && (
        <Muted>
          Sites:{' '}
          {permissions.allowedSites.length > 0
            ? permissions.allowedSites.join(', ')
            : 'qualquer site'}
        </Muted>
      )}
      {permissions.allowedMcpServers.length > 0 && (
        <Muted>Integrações: {permissions.allowedMcpServers.join(', ')}</Muted>
      )}
      {review.workspace && (
        <Muted>
          Espaço de trabalho: {review.workspace.name} ({review.workspace.path})
        </Muted>
      )}
    </Effects>
  );
}
