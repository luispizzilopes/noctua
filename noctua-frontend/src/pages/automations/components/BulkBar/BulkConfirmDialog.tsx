import { ConfirmDialog } from '../../../../components/common';
import type { BulkAction } from '../../../../services/organization/organizationService';

interface BulkConfirmDialogProps {
  action: BulkAction;
  // Quantas automações serão afetadas e de onde vêm ("3 automações selecionadas", "pasta Kerdos e subpastas").
  count: number;
  scope: string;
  destinationName: string | null;
  loading: boolean;
  error: string | null;
  onConfirm: () => void;
  onCancel: () => void;
}

const plural = (count: number) => `${count} ${count === 1 ? 'automação' : 'automações'}`;

function describe(action: BulkAction, count: number, destinationName: string | null) {
  switch (action.kind) {
    case 'Activate':
      return {
        title: `Ativar ${plural(count)}?`,
        text: 'Cada uma passa pela validação de ativação. As que não passarem continuam como estão e aparecem no resultado com o motivo.',
        label: 'Ativar',
      };
    case 'Pause':
      return {
        title: `Pausar ${plural(count)}?`,
        text: 'As execuções em andamento terminam normalmente; só deixam de ser criadas novas.',
        label: 'Pausar',
      };
    case 'Move':
      return {
        title: `Mover ${plural(count)}?`,
        text: `Destino: ${destinationName ?? 'sem pasta (raiz)'}. Mover não altera gatilhos, permissões nem execuções.`,
        label: 'Mover',
      };
    case 'AddTag':
      return {
        title: `Adicionar a etiqueta "${action.tag}" a ${plural(count)}?`,
        text: 'Uma grafia equivalente reaproveita a etiqueta que já existe.',
        label: 'Adicionar',
      };
    case 'RemoveTag':
      return {
        title: `Remover a etiqueta "${action.tag}" de ${plural(count)}?`,
        text: 'Quem não tem a etiqueta é ignorado.',
        label: 'Remover',
      };
  }
}

export function BulkConfirmDialog({
  action,
  count,
  scope,
  destinationName,
  loading,
  error,
  onConfirm,
  onCancel,
}: BulkConfirmDialogProps) {
  const { title, text, label } = describe(action, count, destinationName);
  return (
    <ConfirmDialog
      title={title}
      confirmLabel={label}
      loading={loading}
      error={error}
      onConfirm={onConfirm}
      onCancel={onCancel}
    >
      <p>{scope}</p>
      <p>{text}</p>
      <p>Nenhuma automação é excluída.</p>
    </ConfirmDialog>
  );
}
