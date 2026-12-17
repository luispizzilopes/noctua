import { useState } from 'react';
import { Button, FormError, Modal, Select, Stack, Textarea } from '../../common';
import type { RejectMode } from '../../../types/run';

interface RejectModalProps {
  loading: boolean;
  error: string | null;
  onReject: (mode: RejectMode, comment: string | null) => void;
  onClose: () => void;
}

// Rejeitar encerra a execução ou pede para refazer a etapa anterior, o que exige comentário (RN-S22 a RN-S25).
export function RejectModal({ loading, error, onReject, onClose }: RejectModalProps) {
  const [mode, setMode] = useState<RejectMode>('End');
  const [comment, setComment] = useState('');
  const needsComment = mode === 'Redo';
  const valid = !needsComment || comment.trim().length > 0;

  return (
    <Modal
      title="Rejeitar aprovação"
      onClose={onClose}
      actions={
        <>
          <Button onClick={onClose}>Cancelar</Button>
          <Button
            variant="danger"
            loading={loading}
            disabled={!valid}
            onClick={() => onReject(mode, comment.trim() || null)}
          >
            Rejeitar
          </Button>
        </>
      }
    >
      <Stack $gap={12}>
        <Select
          label="O que fazer"
          value={mode}
          onChange={(event) => setMode(event.target.value as RejectMode)}
          options={[
            { value: 'End', label: 'Encerrar a execução' },
            { value: 'Redo', label: 'Pedir para refazer a etapa anterior' },
          ]}
        />
        <Textarea
          label={needsComment ? 'Comentário (obrigatório)' : 'Motivo (opcional)'}
          value={comment}
          onChange={(event) => setComment(event.target.value)}
          hint={
            needsComment
              ? 'A etapa roda de novo com a saída original e este comentário como contexto.'
              : undefined
          }
        />
        <FormError message={error} />
      </Stack>
    </Modal>
  );
}
