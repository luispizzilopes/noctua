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
import { useSecretMutations, useSecrets } from '../../../../hooks/useSecrets';
import type { SecretResponse } from '../../../../services/secret/secretService';
import { SecretFormModal } from './SecretFormModal';

export function SecretsCard() {
  const { secrets, loading, error, reload } = useSecrets();
  const { create, update, remove } = useSecretMutations();
  const toast = useToast();
  const [editing, setEditing] = useState<SecretResponse | 'new' | null>(null);
  const [deleting, setDeleting] = useState<SecretResponse | null>(null);

  const saveMutation = editing === 'new' ? create : update;

  async function handleSave(values: { name: string; value: string; description: string | null }) {
    const saved =
      editing === 'new'
        ? await create.execute(values)
        : await update.execute(values.name, {
            value: values.value || null,
            description: values.description,
          });
    if (saved) {
      toast.show('Segredo salvo.', 'success');
      setEditing(null);
      reload();
    }
  }

  async function handleDelete() {
    if (!deleting) return;
    const done = await remove.execute(deleting.name);
    if (done !== null) {
      toast.show('Segredo excluído.', 'success');
      setDeleting(null);
      reload();
    }
  }

  return (
    <Card
      title="Cofre de segredos"
      actions={
        <Button size="sm" onClick={() => setEditing('new')}>
          <Plus size={14} /> Adicionar
        </Button>
      }
    >
      <Stack $gap={8}>
        <Muted>
          Os valores são cifrados, mascarados nos logs e nunca exibidos depois de salvos.
        </Muted>
        {loading && <Loading />}
        <FormError message={error} />
        {!loading && secrets.length === 0 && (
          <EmptyState
            title="Nenhum segredo"
            description="Guarde tokens e chaves usados pelas automações."
          />
        )}
        <div>
          {secrets.map((secret) => (
            <ListItem key={secret.name}>
              <Stack $gap={2}>
                <strong className="mono">{secret.name}</strong>
                {secret.description && <Muted>{secret.description}</Muted>}
              </Stack>
              <Spacer />
              {!secret.readable && <Chip tone="err">Ilegível</Chip>}
              <Button
                size="sm"
                aria-label={`Editar ${secret.name}`}
                onClick={() => setEditing(secret)}
              >
                <Pencil size={14} />
              </Button>
              <Button
                size="sm"
                variant="danger"
                aria-label={`Excluir ${secret.name}`}
                onClick={() => {
                  remove.reset();
                  setDeleting(secret);
                }}
              >
                <Trash2 size={14} />
              </Button>
            </ListItem>
          ))}
        </div>
      </Stack>
      {editing && (
        <SecretFormModal
          secret={editing === 'new' ? null : editing}
          saving={saveMutation.loading}
          error={saveMutation.error}
          onSave={handleSave}
          onClose={() => setEditing(null)}
        />
      )}
      {deleting && (
        <ConfirmDialog
          title="Excluir segredo"
          confirmLabel="Excluir"
          danger
          loading={remove.loading}
          error={remove.error}
          onConfirm={handleDelete}
          onCancel={() => setDeleting(null)}
        >
          Excluir <strong>{deleting.name}</strong>? Automações que o usam passam a ter uma
          pendência.
        </ConfirmDialog>
      )}
    </Card>
  );
}
