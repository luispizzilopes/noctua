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
import { emailFormatOptions } from '../../../../data/emailLabels';
import { useEmailTemplateMutations, useEmailTemplates } from '../../../../hooks/useEmail';
import type {
  EmailTemplatePayload,
  EmailTemplateResponse,
} from '../../../../services/email/emailService';
import { EmailTemplateFormModal } from './EmailTemplateFormModal';

export function EmailTemplatesCard() {
  const { templates, loading, error, reload } = useEmailTemplates();
  const { create, update, remove, preview } = useEmailTemplateMutations();
  const toast = useToast();
  const [editing, setEditing] = useState<EmailTemplateResponse | 'new' | null>(null);
  const [deleting, setDeleting] = useState<EmailTemplateResponse | null>(null);

  const saveMutation = editing === 'new' ? create : update;

  async function handleSave(values: EmailTemplatePayload) {
    const saved =
      editing === 'new'
        ? await create.execute(values)
        : editing && (await update.execute(editing.id, values));
    if (saved) {
      toast.show('Modelo salvo.', 'success');
      setEditing(null);
      reload();
    }
  }

  async function handleDelete() {
    if (!deleting) return;
    const done = await remove.execute(deleting.id);
    if (done !== null) {
      toast.show('Modelo excluído.', 'success');
      setDeleting(null);
      reload();
    }
  }

  return (
    <Card
      title="Modelos de e-mail"
      actions={
        <Button
          size="sm"
          onClick={() => {
            create.reset();
            preview.reset();
            setEditing('new');
          }}
        >
          <Plus size={14} /> Adicionar
        </Button>
      }
    >
      <Stack $gap={8}>
        <Muted>
          Texto simples ou HTML reutilizável pelas automações. Quem não quiser um modelo pode
          escrever uma mensagem simples direto na automação.
        </Muted>
        {loading && <Loading />}
        <FormError message={error} />
        {!loading && templates.length === 0 && (
          <EmptyState
            title="Nenhum modelo"
            description="Crie um modelo com o assunto e o corpo que as automações vão enviar."
          />
        )}
        <div>
          {templates.map((template) => (
            <ListItem key={template.id}>
              <Stack $gap={2}>
                <strong>{template.name}</strong>
                <Muted>{template.description ?? template.subject}</Muted>
              </Stack>
              <Spacer />
              <Chip tone={template.format === 'Html' ? 'info' : 'muted'}>
                {emailFormatOptions.find((o) => o.value === template.format)?.label}
              </Chip>
              <Button
                size="sm"
                aria-label={`Editar ${template.name}`}
                onClick={() => {
                  update.reset();
                  preview.reset();
                  setEditing(template);
                }}
              >
                <Pencil size={14} />
              </Button>
              <Button
                size="sm"
                variant="danger"
                aria-label={`Excluir ${template.name}`}
                onClick={() => {
                  remove.reset();
                  setDeleting(template);
                }}
              >
                <Trash2 size={14} />
              </Button>
            </ListItem>
          ))}
        </div>
      </Stack>
      {editing && (
        <EmailTemplateFormModal
          template={editing === 'new' ? null : editing}
          saving={saveMutation.loading}
          error={saveMutation.error}
          previewing={preview.loading}
          previewError={preview.error}
          onPreview={preview.execute}
          onSave={handleSave}
          onClose={() => setEditing(null)}
        />
      )}
      {deleting && (
        <ConfirmDialog
          title="Excluir modelo"
          confirmLabel="Excluir"
          danger
          loading={remove.loading}
          error={remove.error}
          onConfirm={handleDelete}
          onCancel={() => setDeleting(null)}
        >
          Excluir <strong>{deleting.name}</strong>? Modelos usados por alguma automação não podem
          ser excluídos.
        </ConfirmDialog>
      )}
    </Card>
  );
}
