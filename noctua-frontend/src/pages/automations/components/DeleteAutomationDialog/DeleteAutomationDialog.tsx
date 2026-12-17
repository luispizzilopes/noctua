import { useState } from 'react';
import { ConfirmDialog, Row, Stack, Toggle } from '../../../../components/common';

interface DeleteAutomationDialogProps {
  name: string;
  loading: boolean;
  error: string | null;
  onConfirm: (keepHistory: boolean) => void;
  onCancel: () => void;
}

// Exclusão sempre confirmada, perguntando o destino do histórico e das tarefas (RN-A11).
export function DeleteAutomationDialog({
  name,
  loading,
  error,
  onConfirm,
  onCancel,
}: DeleteAutomationDialogProps) {
  const [keepHistory, setKeepHistory] = useState(true);

  return (
    <ConfirmDialog
      title="Excluir automação"
      confirmLabel="Excluir"
      danger
      loading={loading}
      error={error}
      onConfirm={() => onConfirm(keepHistory)}
      onCancel={onCancel}
    >
      <Stack $gap={12}>
        <span>
          Excluir <strong>{name}</strong>? Esta ação não pode ser desfeita.
        </span>
        <Row>
          <Toggle
            label="Manter histórico e tarefas"
            checked={keepHistory}
            onChange={setKeepHistory}
          />
          Manter o histórico de execuções e as tarefas geradas
        </Row>
      </Stack>
    </ConfirmDialog>
  );
}
