import { ConfirmDialog } from '../../../../components/common';
import type { FolderNode } from '../../../../services/organization/organizationService';

interface DeleteFolderDialogProps {
  folder: FolderNode;
  parentName: string | null;
  loading: boolean;
  error: string | null;
  onConfirm: () => void;
  onCancel: () => void;
}

const plural = (count: number, one: string, many: string) => `${count} ${count === 1 ? one : many}`;

// Excluir uma pasta nunca exclui automações: elas e as subpastas sobem para a pasta pai (RN-A18).
export function DeleteFolderDialog({
  folder,
  parentName,
  loading,
  error,
  onConfirm,
  onCancel,
}: DeleteFolderDialogProps) {
  const subfolders = folder.children.length;
  return (
    <ConfirmDialog
      title={`Excluir a pasta ${folder.name}?`}
      confirmLabel="Excluir pasta"
      danger
      loading={loading}
      error={error}
      onConfirm={onConfirm}
      onCancel={onCancel}
    >
      <p>
        {plural(folder.automationCount, 'automação', 'automações')} e{' '}
        {plural(subfolders, 'subpasta', 'subpastas')} sobem para{' '}
        <strong>{parentName ?? 'a raiz (sem pasta)'}</strong>. Nenhuma automação é excluída.
      </p>
    </ConfirmDialog>
  );
}
