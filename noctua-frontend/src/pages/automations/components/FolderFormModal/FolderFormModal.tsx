import { useState, type FormEvent } from 'react';
import { Button, FormError, Input, Modal } from '../../../../components/common';
import type { FolderNode } from '../../../../services/organization/organizationService';

interface FolderFormModalProps {
  // Criar: a pasta pai (nulo = raiz). Renomear: a pasta.
  mode: { type: 'create'; parent: FolderNode | null } | { type: 'rename'; folder: FolderNode };
  loading: boolean;
  error: string | null;
  onSubmit: (name: string) => void;
  onClose: () => void;
}

export function FolderFormModal({ mode, loading, error, onSubmit, onClose }: FolderFormModalProps) {
  const [name, setName] = useState(mode.type === 'rename' ? mode.folder.name : '');
  const creating = mode.type === 'create';

  function submit(event: FormEvent) {
    event.preventDefault();
    if (name.trim()) onSubmit(name.trim());
  }

  const title = creating
    ? mode.parent
      ? `Nova subpasta em ${mode.parent.name}`
      : 'Nova pasta'
    : `Renomear ${mode.folder.name}`;

  return (
    <Modal
      title={title}
      onClose={onClose}
      actions={
        <>
          <Button onClick={onClose}>Cancelar</Button>
          <Button variant="primary" loading={loading} disabled={!name.trim()} onClick={submit}>
            {creating ? 'Criar' : 'Renomear'}
          </Button>
        </>
      }
    >
      <form onSubmit={submit}>
        <Input
          label="Nome"
          value={name}
          maxLength={60}
          autoFocus
          onChange={(event) => setName(event.target.value)}
          hint="Único dentro da pasta; sem / nem \\. As pastas têm até 3 níveis."
        />
        <FormError message={error} />
      </form>
    </Modal>
  );
}
