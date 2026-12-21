import { useState } from 'react';
import { FileText, Pencil, Plus, Trash2 } from 'lucide-react';
import {
  Button,
  CardGrid,
  Chip,
  ConfirmDialog,
  EmptyState,
  FormError,
  ItemCard,
  Loading,
  SectionHeader,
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

  const addButton = (
    <Button
      variant="primary"
      onClick={() => {
        create.reset();
        preview.reset();
        setEditing('new');
      }}
    >
      <Plus size={14} /> Novo modelo
    </Button>
  );

  return (
    <Stack>
      <SectionHeader
        title="Modelos de mensagem"
        description="Texto simples ou HTML reutilizável pelas automações. Quem não quiser um modelo pode escrever uma mensagem simples direto na automação."
        actions={templates.length > 0 ? addButton : undefined}
      />
      {loading && <Loading />}
      <FormError message={error} />
      {!loading && templates.length === 0 && (
        <EmptyState
          framed
          title="Nenhum modelo de mensagem"
          description="Crie um modelo com o assunto e o corpo que as automações vão enviar."
          action={addButton}
        />
      )}
      <CardGrid>
        {templates.map((template) => (
          <ItemCard
            key={template.id}
            icon={FileText}
            title={template.name}
            subtitle={template.subject}
            description={template.description ?? undefined}
            badges={
              <Chip tone={template.format === 'Html' ? 'info' : 'muted'}>
                {emailFormatOptions.find((o) => o.value === template.format)?.label}
              </Chip>
            }
            actions={
              <>
                <Button
                  size="sm"
                  aria-label={`Editar ${template.name}`}
                  onClick={() => {
                    update.reset();
                    preview.reset();
                    setEditing(template);
                  }}
                >
                  <Pencil size={14} /> Editar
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
              </>
            }
          />
        ))}
      </CardGrid>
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
    </Stack>
  );
}
