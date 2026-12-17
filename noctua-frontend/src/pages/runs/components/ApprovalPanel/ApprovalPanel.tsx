import { useState } from 'react';
import { Check, X } from 'lucide-react';
import { Button, FormError, Muted, Row, Stack, Textarea } from '../../../../components/common';
import type { ApprovalResponse, RunResponse } from '../../../../types/run';
import { formatDateTime, formatRelative } from '../../../../utils/formatters';
import { Panel } from './ApprovalPanel.styles';

interface ApprovalPanelProps {
  run: RunResponse;
  approval: ApprovalResponse;
  stepNames: Record<string, string>;
  approving: boolean;
  error: string | null;
  onApprove: (editedSummary: string | null) => void;
  onReject: () => void;
}

// Aprovação pendente: o usuário pode editar o resumo da etapa anterior antes de aprovar (RN-S08).
export function ApprovalPanel({
  run,
  approval,
  stepNames,
  approving,
  error,
  onApprove,
  onReject,
}: ApprovalPanelProps) {
  const output = run.steps.find((step) => step.id === approval.stepRunId)?.output;
  const original = output?.summary ?? '';
  const [summary, setSummary] = useState(original);
  const edited = summary !== original;
  const name = (key: string) => stepNames[key] ?? key;

  return (
    <Panel>
      <strong>Aprovação pendente</strong>
      <Muted>
        Depois de <b>{name(approval.sourceStepKey)}</b>, a execução segue para{' '}
        <b>{name(approval.nextStepKey)}</b> se você aprovar. Expira{' '}
        {formatRelative(approval.expiresAtUtc)} ({formatDateTime(approval.expiresAtUtc)}).
      </Muted>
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
