import { useState } from 'react';
import { KeyRound, Pencil, Plus, ShieldCheck, Trash2 } from 'lucide-react';
import {
  Button,
  Callout,
  CardGrid,
  ConfirmDialog,
  EmptyState,
  FormError,
  ItemCard,
  Loading,
  Row,
  SearchField,
  SectionHeader,
  Stack,
  StatusDot,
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
  const [query, setQuery] = useState('');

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

  const term = query.trim().toLowerCase();
  const visible = secrets.filter(
    (secret) => !term || `${secret.name} ${secret.description ?? ''}`.toLowerCase().includes(term),
  );

  const addButton = (
    <Button variant="primary" onClick={() => setEditing('new')}>
      <Plus size={14} /> Novo segredo
    </Button>
  );

  return (
    <Stack>
      <Callout icon={ShieldCheck} title="Guardado só nesta máquina">
        Os valores são cifrados, mascarados nos logs e nunca exibidos depois de salvos. As
        automações os usam pelo nome.
      </Callout>
      {secrets.length > 0 && (
        <SectionHeader
          title={`${secrets.length} ${secrets.length === 1 ? 'segredo' : 'segredos'}`}
          actions={
            <Row>
              {secrets.length > 5 && (
                <SearchField value={query} onChange={setQuery} placeholder="Buscar segredo" />
              )}
              {addButton}
            </Row>
          }
        />
      )}
      {loading && <Loading />}
      <FormError message={error} />
      {!loading && secrets.length === 0 && (
        <EmptyState
          framed
          title="O cofre está vazio"
          description="Guarde tokens e chaves usados pelas automações. Elas os usam pelo nome e o valor nunca aparece nos logs."
          action={addButton}
        />
      )}
      {secrets.length > 0 && visible.length === 0 && (
        <EmptyState title="Nenhum segredo encontrado" description="Mude a busca." />
      )}
      <CardGrid>
        {visible.map((secret) => (
          <ItemCard
            key={secret.name}
            icon={KeyRound}
            mono
            title={secret.name}
            subtitle="••••••••••••"
            description={secret.description ?? undefined}
            alert={!secret.readable}
            badges={
              secret.readable ? (
                <StatusDot tone="ok">Cifrado</StatusDot>
              ) : (
                <StatusDot tone="err">Ilegível: salve o valor de novo</StatusDot>
              )
            }
            actions={
              <>
                <Button
                  size="sm"
                  aria-label={`Editar ${secret.name}`}
                  onClick={() => setEditing(secret)}
                >
                  <Pencil size={14} /> Editar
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
              </>
            }
          />
        ))}
      </CardGrid>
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
    </Stack>
  );
}
