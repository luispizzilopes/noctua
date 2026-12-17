import { useState, type FormEvent } from 'react';
import {
  Button,
  FormError,
  FormGrid,
  Input,
  Modal,
  Select,
  Stack,
  Textarea,
} from '../../../../components/common';
import type {
  LocalChangesPolicy,
  WorkspacePayload,
  WorkspaceResponse,
} from '../../../../services/workspace/workspaceService';

interface WorkspaceFormModalProps {
  workspace: WorkspaceResponse | null;
  saving: boolean;
  error: string | null;
  onSave: (payload: WorkspacePayload) => void;
  onClose: () => void;
}

const POLICIES = [
  { value: 'IsolatedCopy', label: 'Trabalhar em cópia isolada (recomendado)' },
  { value: 'Fail', label: 'Falhar se houver alterações locais' },
];

export function WorkspaceFormModal({
  workspace,
  saving,
  error,
  onSave,
  onClose,
}: WorkspaceFormModalProps) {
  const [name, setName] = useState(workspace?.name ?? '');
  const [path, setPath] = useState(workspace?.path ?? '');
  const [description, setDescription] = useState(workspace?.description ?? '');
  const [baseBranch, setBaseBranch] = useState(workspace?.baseBranch ?? '');
  const [policy, setPolicy] = useState<LocalChangesPolicy>(
    workspace?.localChangesPolicy ?? 'IsolatedCopy',
  );

  function handleSubmit(event: FormEvent) {
    event.preventDefault();
    onSave({
      name: name.trim(),
      path: path.trim(),
      description: description.trim() || null,
      baseBranch: baseBranch.trim() || null,
      localChangesPolicy: policy,
    });
  }

  return (
    <Modal
      title={workspace ? 'Editar espaço de trabalho' : 'Novo espaço de trabalho'}
      onClose={onClose}
    >
      <form onSubmit={handleSubmit}>
        <Stack $gap={12}>
          <Input label="Nome" value={name} onChange={(e) => setName(e.target.value)} required />
          <Input
            label="Pasta"
            value={path}
            onChange={(e) => setPath(e.target.value)}
            placeholder="/Users/voce/projetos/app"
            hint="Pasta ou repositório git. Pastas sensíveis (pessoal, chaves, sistema) são recusadas."
            required
          />
          <Textarea
            label="Descrição"
            value={description}
            onChange={(e) => setDescription(e.target.value)}
          />
          <FormGrid>
            <Input
              label="Branch base"
              value={baseBranch}
              onChange={(e) => setBaseBranch(e.target.value)}
              placeholder="main"
              hint="Só para repositórios."
            />
            <Select
              label="Alterações locais"
              value={policy}
              onChange={(e) => setPolicy(e.target.value as LocalChangesPolicy)}
              options={POLICIES}
            />
          </FormGrid>
          <FormError message={error} />
          <Stack $gap={8}>
            <Button
              type="submit"
              variant="primary"
              loading={saving}
              disabled={!name.trim() || !path.trim()}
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
