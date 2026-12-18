import { useState } from 'react';
import { Pencil, Plus, Trash2 } from 'lucide-react';
import {
  Button,
  Card,
  Chip,
  ConfirmDialog,
  EmptyState,
  FormError,
  ListItem,
  Loading,
  Muted,
  Spacer,
  Stack,
  useToast,
} from '../../../../components/common';
import { useWorkspaceMutations, useWorkspaces } from '../../../../hooks/useWorkspaces';
import type {
  WorkspacePayload,
  WorkspaceResponse,
} from '../../../../services/workspace/workspaceService';
import { WorkspaceFormModal } from '../../../../components/forms/WorkspaceFormModal/WorkspaceFormModal';

export function WorkspacesCard() {
  const { workspaces, loading, error, reload } = useWorkspaces();
  const { create, update, remove } = useWorkspaceMutations();
  const toast = useToast();
  const [editing, setEditing] = useState<WorkspaceResponse | 'new' | null>(null);
  const [deleting, setDeleting] = useState<WorkspaceResponse | null>(null);

  const saveMutation = editing === 'new' ? create : update;

  async function handleSave(payload: WorkspacePayload) {
    const saved =
      editing === 'new'
        ? await create.execute(payload)
        : await update.execute((editing as WorkspaceResponse).id, payload);
    if (saved) {
      toast.show('Espaço de trabalho salvo.', 'success');
      setEditing(null);
      reload();
    }
  }

  async function handleDelete() {
    if (!deleting) return;
    const done = await remove.execute(deleting.id);
    if (done !== null) {
      toast.show('Espaço de trabalho excluído.', 'success');
      setDeleting(null);
      reload();
    }
  }

  return (
    <Card
      title="Espaços de trabalho"
      actions={
        <Button size="sm" onClick={() => setEditing('new')}>
          <Plus size={14} /> Adicionar
        </Button>
      }
    >
      {loading && <Loading />}
      <FormError message={error} />
      {!loading && workspaces.length === 0 && (
        <EmptyState
          title="Nenhum espaço de trabalho"
          description="Cadastre as pastas e repositórios em que as automações podem trabalhar."
        />
      )}
      {workspaces.map((workspace) => (
        <ListItem key={workspace.id}>
          <Stack $gap={2}>
            <strong>{workspace.name}</strong>
            <Muted>{workspace.path}</Muted>
          </Stack>
          <Spacer />
          <Chip tone="muted">{workspace.kind === 'Repository' ? 'Repositório' : 'Pasta'}</Chip>
          {!workspace.available && <Chip tone="err">Indisponível</Chip>}
          <Button
            size="sm"
            aria-label={`Editar ${workspace.name}`}
            onClick={() => setEditing(workspace)}
          >
            <Pencil size={14} />
          </Button>
          <Button
            size="sm"
            variant="danger"
            aria-label={`Excluir ${workspace.name}`}
            onClick={() => {
              remove.reset();
              setDeleting(workspace);
            }}
          >
            <Trash2 size={14} />
          </Button>
        </ListItem>
      ))}
      {editing && (
        <WorkspaceFormModal
          workspace={editing === 'new' ? null : editing}
          saving={saveMutation.loading}
          error={saveMutation.error}
          onSave={handleSave}
          onClose={() => setEditing(null)}
        />
      )}
      {deleting && (
        <ConfirmDialog
          title="Excluir espaço de trabalho"
          confirmLabel="Excluir"
          danger
          loading={remove.loading}
          error={remove.error}
          onConfirm={handleDelete}
          onCancel={() => setDeleting(null)}
        >
          Excluir <strong>{deleting.name}</strong>? Os arquivos da pasta não são apagados.
        </ConfirmDialog>
      )}
    </Card>
  );
}
