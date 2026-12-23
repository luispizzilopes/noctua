import { useState } from 'react';
import { Button, Card, FormError, Input, Muted, Row, Stack } from '../../../../components/common';
import { AutomationSummary } from '../../../../components/forms/AutomationSummary/AutomationSummary';
import type { PathFacts, Proposal } from '../../../../services/assistant/assistantService';
import { describeFacts } from '../PathRequestCard/PathRequestCard';

interface ProposalReviewProps {
  proposal: Proposal;
  paths: Record<string, PathFacts>;
  creating: boolean;
  error: string | null;
  nameConflict: boolean;
  editing?: boolean;
  onCreate: (newName?: string) => void;
  onAdjust: () => void;
  onDiscard: () => void;
}

// Revisão antes de criar (RN-A14): o que a automação faz, com permissões e instruções completas. Criar é só rascunho.
export function ProposalReview({
  proposal,
  paths,
  creating,
  error,
  nameConflict,
  editing = false,
  onCreate,
  onAdjust,
  onDiscard,
}: ProposalReviewProps) {
  const first = proposal.analysis.automations[0];
  const [newName, setNewName] = useState(first ? `${first.name} (2)` : '');
  const used = proposal.analysis.automations
    .flatMap((a) => a.pendencies)
    .filter((p) => p.kind === 'Workspace')
    .map((p) => paths[p.key])
    .filter((facts): facts is PathFacts => Boolean(facts));

  return (
    <Card title={editing ? 'Revise antes de aplicar' : 'Revise antes de criar'}>
      <Stack $gap={16}>
        <Muted>
          {editing
            ? 'Nada foi alterado ainda. Ao confirmar, as mudanças são aplicadas e a automação volta a rascunho para você revisar e ativar de novo. A versão anterior fica no histórico.'
            : 'Nada foi criado ainda. Ao confirmar, a automação nasce como rascunho e você decide quando ativar.'}
        </Muted>

        {proposal.opensPullRequests && (
          <Muted>
            Esta automação envia código e abre pull requests. O Noctua nunca faz merge nem mexe na
            branch base.
          </Muted>
        )}

        {proposal.analysis.automations.map((automation) => (
          <AutomationSummary key={automation.name} automation={automation} />
        ))}

        {used.length > 0 && (
          <Stack $gap={4}>
            <strong>Espaços de trabalho que serão cadastrados ou reaproveitados</strong>
            {used.map((facts) => (
              <Muted key={facts.key}>
                <code>{facts.path}</code> · {describeFacts(facts)}
              </Muted>
            ))}
          </Stack>
        )}

        {nameConflict && !editing && (
          <Input
            label="Já existe uma automação com esse nome. Use outro"
            value={newName}
            onChange={(event) => setNewName(event.target.value)}
          />
        )}

        <FormError message={error} />
        <Row $wrap $gap={8}>
          <Button
            variant="primary"
            loading={creating}
            disabled={nameConflict && !editing && !newName.trim()}
            onClick={() => onCreate(nameConflict && !editing ? newName.trim() : undefined)}
          >
            {editing ? 'Aplicar alterações' : 'Criar rascunho'}
          </Button>
          <Button disabled={creating} onClick={onAdjust}>
            Pedir ajustes
          </Button>
          <Button variant="ghost" disabled={creating} onClick={onDiscard}>
            Descartar
          </Button>
        </Row>
      </Stack>
    </Card>
  );
}
