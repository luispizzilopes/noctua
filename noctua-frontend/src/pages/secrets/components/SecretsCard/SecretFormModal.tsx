import { useState, type FormEvent } from 'react';
import { Button, FormError, Input, Modal, Stack } from '../../../../components/common';
import type { SecretResponse } from '../../../../services/secret/secretService';

interface SecretFormModalProps {
  secret: SecretResponse | null;
  saving: boolean;
  error: string | null;
  onSave: (values: { name: string; value: string; description: string | null }) => void;
  onClose: () => void;
}

export function SecretFormModal({ secret, saving, error, onSave, onClose }: SecretFormModalProps) {
  const [name, setName] = useState(secret?.name ?? '');
  const [value, setValue] = useState('');
  const [description, setDescription] = useState(secret?.description ?? '');
  const editing = secret !== null;

  function handleSubmit(event: FormEvent) {
    event.preventDefault();
    onSave({ name: name.trim(), value, description: description.trim() || null });
  }

  return (
    <Modal title={editing ? `Editar ${secret.name}` : 'Novo segredo'} onClose={onClose}>
      <form onSubmit={handleSubmit}>
        <Stack $gap={12}>
          <Input
            label="Nome"
            value={name}
            onChange={(e) => setName(e.target.value)}
            disabled={editing}
            placeholder="GITHUB_TOKEN"
            required
          />
          <Input
            label={editing ? 'Novo valor' : 'Valor'}
            type="password"
            autoComplete="new-password"
            value={value}
            onChange={(e) => setValue(e.target.value)}
            hint={
              editing
                ? 'Deixe em branco para manter o valor atual. O valor salvo nunca é exibido.'
                : 'Guardado cifrado e nunca mais exibido.'
            }
            required={!editing}
          />
          <Input
            label="Descrição"
            value={description}
            onChange={(e) => setDescription(e.target.value)}
          />
          <FormError message={error} />
          <Stack $gap={8}>
            <Button
              type="submit"
              variant="primary"
              loading={saving}
              disabled={!name.trim() || (!editing && !value)}
            >
              Salvar
            </Button>
            <Button onClick={onClose}>Cancelar</Button>
          </Stack>
        </Stack>
      </form>
    </Modal>
  );
}
