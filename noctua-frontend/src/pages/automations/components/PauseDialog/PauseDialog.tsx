import { useState } from 'react';
import { ConfirmDialog, Row, Stack, Toggle } from '../../../../components/common';

interface PauseDialogProps {
  name: string;
  loading: boolean;
  error: string | null;
  onConfirm: (cancelRunning: boolean) => void;
  onCancel: () => void;
}

// Pausar não interrompe a execução em andamento; o usuário escolhe deixá-la terminar ou cancelar (RN-A07).
export function PauseDialog({ name, loading, error, onConfirm, onCancel }: PauseDialogProps) {
  const [cancelRunning, setCancelRunning] = useState(false);

  return (
    <ConfirmDialog
      title="Pausar automação"
      confirmLabel="Pausar"
      loading={loading}
      error={error}
      onConfirm={() => onConfirm(cancelRunning)}
      onCancel={onCancel}
    >
      <Stack $gap={12}>
        <span>
          Pausar <strong>{name}</strong>? Novas execuções deixam de ser disparadas.
        </span>
        <Row>
          <Toggle
            label="Cancelar execução em andamento"
            checked={cancelRunning}
            onChange={setCancelRunning}
          />
          Cancelar também a execução em andamento (senão ela termina normalmente)
        </Row>
      </Stack>
    </ConfirmDialog>
  );
}
