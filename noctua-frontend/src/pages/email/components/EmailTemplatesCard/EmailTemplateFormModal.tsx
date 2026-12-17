import { useState, type FormEvent } from 'react';
import {
  Button,
  Chip,
  FormError,
  FormGrid,
  Input,
  Modal,
  Muted,
  Select,
  Stack,
  Textarea,
} from '../../../../components/common';
import { emailFormatOptions, emailPlaceholders } from '../../../../data/emailLabels';
import type {
  EmailFormat,
  EmailPreviewResponse,
  EmailTemplatePayload,
  EmailTemplateResponse,
} from '../../../../services/email/emailService';
import { Mono, PlaceholderList, Preview } from '../../EmailPage.styles';

interface EmailTemplateFormModalProps {
  template: EmailTemplateResponse | null;
  saving: boolean;
  error: string | null;
  previewing: boolean;
  previewError: string | null;
  onPreview: (
    values: Pick<EmailTemplatePayload, 'subject' | 'body' | 'format'>,
  ) => Promise<EmailPreviewResponse | null>;
  onSave: (values: EmailTemplatePayload) => void;
  onClose: () => void;
}

export function EmailTemplateFormModal({
  template,
  saving,
  error,
  previewing,
  previewError,
  onPreview,
  onSave,
  onClose,
}: EmailTemplateFormModalProps) {
  const editing = template !== null;
  const [name, setName] = useState(template?.name ?? '');
  const [description, setDescription] = useState(template?.description ?? '');
  const [format, setFormat] = useState<EmailFormat>(template?.format ?? 'PlainText');
  const [subject, setSubject] = useState(template?.subject ?? '');
  const [body, setBody] = useState(template?.body ?? '');
  const [preview, setPreview] = useState<EmailPreviewResponse | null>(null);

  function handleSubmit(event: FormEvent) {
    event.preventDefault();
    onSave({ name: name.trim(), description: description.trim() || null, subject, body, format });
  }

  async function handlePreview() {
    setPreview(await onPreview({ subject, body, format }));
  }

  return (
    <Modal
      title={editing ? `Editar ${template.name}` : 'Novo modelo de e-mail'}
      onClose={onClose}
      wide
    >
      <form onSubmit={handleSubmit}>
        <Stack $gap={12}>
          <FormGrid $min={240}>
            <Input
              label="Nome do modelo"
              value={name}
              onChange={(e) => setName(e.target.value)}
              placeholder="Resumo diário"
              required
            />
            <Select
              label="Formato"
              value={format}
              onChange={(e) => {
                setFormat(e.target.value as EmailFormat);
                setPreview(null);
              }}
              options={emailFormatOptions}
            />
          </FormGrid>
          <Input
            label="Descrição"
            value={description}
            onChange={(e) => setDescription(e.target.value)}
          />
          <Input
            label="Assunto"
            value={subject}
            onChange={(e) => setSubject(e.target.value)}
            placeholder="{automacao} — {execucao.estado}"
            required
          />
          <Mono>
            <Textarea
              label={format === 'Html' ? 'Corpo (HTML)' : 'Corpo (texto)'}
              value={body}
              onChange={(e) => setBody(e.target.value)}
              rows={10}
              spellCheck={false}
              placeholder={
                format === 'Html'
                  ? '<h2>{automacao}</h2>\n<p>{execucao.resumo}</p>'
                  : '{automacao} terminou: {execucao.estado}\n\n{execucao.resumo}'
              }
              hint={
                format === 'Html'
                  ? 'Os valores trocados nos marcadores entram escapados, sem quebrar o seu HTML.'
                  : undefined
              }
              required
            />
          </Mono>
          <Stack $gap={6}>
            <Muted>Marcadores disponíveis (clique para copiar para o corpo):</Muted>
            <PlaceholderList>
              {emailPlaceholders.map((placeholder) => (
                <button
                  key={placeholder.token}
                  type="button"
                  title={placeholder.description}
                  onClick={() => setBody((current) => `${current}${placeholder.token}`)}
                  style={{ background: 'none', border: 0, padding: 0, cursor: 'pointer' }}
                >
                  <Chip tone="muted">{placeholder.token}</Chip>
                </button>
              ))}
            </PlaceholderList>
          </Stack>
          {preview && (
            <Stack $gap={6}>
              <strong>Prévia com dados de exemplo</strong>
              <Muted>Assunto: {preview.subject}</Muted>
              {preview.format === 'Html' ? (
                // Sandbox sem scripts: a prévia mostra o HTML do usuário sem executá-lo.
                <iframe
                  title="Prévia do e-mail"
                  sandbox=""
                  srcDoc={preview.body}
                  style={{
                    width: '100%',
                    height: 220,
                    border: '1px solid var(--border)',
                    borderRadius: 8,
                    background: '#fff',
                  }}
                />
              ) : (
                <Preview style={{ whiteSpace: 'pre-wrap' }}>{preview.body}</Preview>
              )}
            </Stack>
          )}
          <FormError message={error ?? previewError} />
          <Stack $gap={8}>
            <Button
              type="submit"
              variant="primary"
              loading={saving}
              disabled={!name.trim() || !subject.trim() || !body.trim()}
            >
              Salvar
            </Button>
            <Button
              onClick={handlePreview}
              loading={previewing}
              disabled={!subject.trim() || !body.trim()}
            >
              Prévia
            </Button>
            <Button onClick={onClose}>Cancelar</Button>
          </Stack>
        </Stack>
      </form>
    </Modal>
  );
}
