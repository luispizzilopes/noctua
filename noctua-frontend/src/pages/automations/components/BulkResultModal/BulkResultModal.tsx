import { Button, Chip, Modal, Row, type Tone } from '../../../../components/common';
import type {
  BulkOutcome,
  BulkResponse,
} from '../../../../services/organization/organizationService';
import { Item, List } from './BulkResultModal.styles';

const OUTCOMES: Record<BulkOutcome, { label: string; tone: Tone }> = {
  Done: { label: 'Feito', tone: 'ok' },
  Skipped: { label: 'Ignorada', tone: 'muted' },
  Failed: { label: 'Falhou', tone: 'err' },
};

interface BulkResultModalProps {
  result: BulkResponse;
  onClose: () => void;
}

// Resultado por automação: a falha de uma não impede as demais (RN-A21).
export function BulkResultModal({ result, onClose }: BulkResultModalProps) {
  return (
    <Modal
      title="Resultado da ação em lote"
      onClose={onClose}
      wide
      actions={
        <Button variant="primary" onClick={onClose}>
          Fechar
        </Button>
      }
    >
      <Row $gap={8} $wrap>
        <Chip tone="ok">{result.done} feitas</Chip>
        {result.skipped > 0 && <Chip>{result.skipped} ignoradas</Chip>}
        {result.failed > 0 && <Chip tone="err">{result.failed} com falha</Chip>}
      </Row>
      {result.items.length === 0 ? (
        <p>Nenhuma automação correspondeu à seleção.</p>
      ) : (
        <List>
          {result.items.map((item) => {
            const outcome = OUTCOMES[item.outcome];
            return (
              <Item key={item.automationId}>
                <Chip tone={outcome.tone}>{outcome.label}</Chip>
                <span>{item.name}</span>
                {item.message && <p>{item.message}</p>}
              </Item>
            );
          })}
        </List>
      )}
    </Modal>
  );
}
