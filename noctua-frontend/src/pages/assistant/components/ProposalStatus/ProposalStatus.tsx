import { Link } from 'react-router-dom';
import { Muted } from '../../../../components/common';
import type { ChatMessage } from '../../../../hooks/useAssistantChat';
import { formatDateTime } from '../../../../utils/formatters';

// O desfecho de uma proposta que já não pode ser aplicada (RN-I16, RN-I17): fica no histórico, sem ações.
export function ProposalStatus({ message }: { message: ChatMessage }) {
  switch (message.proposalState) {
    case 'Applied':
      return (
        <Muted role="status">
          Aplicada {formatDateTime(message.appliedAtUtc)}.{' '}
          {message.appliedAutomationId && (
            <Link to={`/automations/${message.appliedAutomationId}`}>Abrir automação</Link>
          )}
        </Muted>
      );
    case 'Applying':
      return <Muted role="status">Aplicando…</Muted>;
    case 'Discarded':
      return <Muted role="status">Proposta descartada.</Muted>;
    case 'Superseded':
      return <Muted role="status">Substituída por uma proposta mais recente.</Muted>;
    default:
      return null;
  }
}
