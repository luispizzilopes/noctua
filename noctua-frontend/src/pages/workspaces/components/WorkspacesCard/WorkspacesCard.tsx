import { useState } from 'react';
import { Folder, GitBranch, Pencil, Plus, Trash2 } from 'lucide-react';
import {
  Button,
  CardGrid,
  Chip,
  ConfirmDialog,
  EmptyState,
  FormError,
  ItemCard,
  Loading,
  SearchField,
  SectionHeader,
  Stack,
  StatusDot,
  useToast,
} from '../../../../components/common';
import { useWorkspaceMutations, useWorkspaces } from '../../../../hooks/useWorkspaces';
import type {
  WorkspacePayload,
  WorkspaceResponse,
} from '../../../../services/workspace/workspaceService';
import { WorkspaceFormModal } from '../../../../components/forms/WorkspaceFormModal/WorkspaceFormModal';
import { HeaderActions } from './WorkspacesCard.styles';

export function WorkspacesCard() {
  const { workspaces, loading, error, reload } = useWorkspaces();
  const { create, update, remove } = useWorkspaceMutations();
  const toast = useToast();
  const [editing, setEditing] = useState<WorkspaceResponse | 'new' | null>(null);
  const [deleting, setDeleting] = useState<WorkspaceResponse | null>(null);
  const [query, setQuery] = useState('');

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

  const term = query.trim().toLowerCase();
  const visible = workspaces.filter(
    (workspace) => !term || `${workspace.name} ${workspace.path}`.toLowerCase().includes(term),
  );
  const unavailable = workspaces.filter((workspace) => !workspace.available).length;

  const addButton = (
    <Button variant="primary" onClick={() => setEditing('new')}>
      <Plus size={14} /> Adicionar espaço
    </Button>
  );

  return (
    <Stack>
      {workspaces.length > 0 && (
        <SectionHeader
          title={`${workspaces.length} ${workspaces.length === 1 ? 'espaço cadastrado' : 'espaços cadastrados'}`}
          description={
            unavailable > 0
              ? `${unavailable} ${unavailable === 1 ? 'pasta não foi encontrada' : 'pastas não foram encontradas'} no computador. Confira o caminho ou remova.`
              : 'Todas as pastas estão disponíveis. Uma etapa só lê e escreve dentro do espaço atribuído a ela.'
          }
          actions={
            <HeaderActions>
              {workspaces.length > 5 && (
                <SearchField value={query} onChange={setQuery} placeholder="Buscar espaço" />
              )}
              {addButton}
            </HeaderActions>
          }
        />
      )}
      {loading && <Loading />}
      <FormError message={error} />
      {!loading && workspaces.length === 0 && (
        <EmptyState
          framed
          title="Nenhum espaço de trabalho ainda"
          description="Cadastre uma pasta ou um repositório do seu computador para as automações lerem e escreverem nele."
          action={addButton}
        />
      )}
      {workspaces.length > 0 && visible.length === 0 && (
        <EmptyState title="Nenhum espaço encontrado" description="Mude a busca." />
      )}
      <CardGrid>
        {visible.map((workspace) => (
          <ItemCard
            key={workspace.id}
            icon={workspace.kind === 'Repository' ? GitBranch : Folder}
            title={workspace.name}
            subtitle={workspace.path}
            alert={!workspace.available}
            badges={
              <>
                <StatusDot tone={workspace.available ? 'ok' : 'err'}>
                  {workspace.available ? 'Disponível' : 'Indisponível'}
                </StatusDot>
                <Chip>{workspace.kind === 'Repository' ? 'Repositório' : 'Pasta'}</Chip>
              </>
            }
            actions={
              <>
                <Button
                  size="sm"
                  aria-label={`Editar ${workspace.name}`}
                  onClick={() => setEditing(workspace)}
                >
                  <Pencil size={14} /> Editar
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
              </>
            }
          />
        ))}
      </CardGrid>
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
    </Stack>
  );
}
