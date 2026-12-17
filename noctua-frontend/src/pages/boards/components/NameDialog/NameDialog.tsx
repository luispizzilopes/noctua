import { useState, type FormEvent } from 'react';
import { Button, FormError, Input, Modal } from '../../../../components/common';

interface NameDialogProps {
  title: string;
  label: string;
  initial?: string;
  loading: boolean;
  error: string | null;
  onSave: (name: string) => void;
  onClose: () => void;
}

export function NameDialog({
  title,
  label,
  initial = '',
  loading,
  error,
  onSave,
  onClose,
}: NameDialogProps) {
  const [name, setName] = useState(initial);

  function handleSubmit(event: FormEvent) {
    event.preventDefault();
    onSave(name.trim());
  }

  return (
    <Modal title={title} onClose={onClose}>
      <form onSubmit={handleSubmit}>
        <Input
          label={label}
          value={name}
          onChange={(event) => setName(event.target.value)}
          autoFocus
          required
        />
        <FormError message={error} />
        <p>
          <Button type="submit" variant="primary" loading={loading} disabled={!name.trim()}>
            Salvar
          </Button>{' '}
          <Button onClick={onClose}>Cancelar</Button>
        </p>
      </form>
    </Modal>
  );
}
