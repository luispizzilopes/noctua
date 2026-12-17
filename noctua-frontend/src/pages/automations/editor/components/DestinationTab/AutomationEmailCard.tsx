import { useEffect, useState } from 'react';
import { Link } from 'react-router-dom';
import {
  Button,
  Card,
  Chip,
  FormError,
  FormGrid,
  Input,
  Loading,
  Muted,
  Row,
  Select,
  Stack,
  TagsInput,
  Textarea,
  Toggle,
  useToast,
} from '../../../../../components/common';
import { emailPlaceholders, emailSendOnOptions } from '../../../../../data/emailLabels';
import {
  useAutomationEmail,
  useAutomationEmailMutations,
  useEmailAccounts,
  useEmailTemplates,
} from '../../../../../hooks/useEmail';
import type {
  AutomationEmailResponse,
  EmailSendOn,
} from '../../../../../services/email/emailService';
import { formatDateTime } from '../../../../../utils/formatters';

type ContentMode = 'template' | 'message';

// O e-mail que a automação envia quando uma execução termina. Não faz parte da definição versionada:
// salva à parte, como as preferências de notificação.
export function AutomationEmailCard({ automationId }: { automationId: string }) {
  const { rule, loading, error, setRule } = useAutomationEmail(automationId);
  const { accounts, loading: loadingAccounts } = useEmailAccounts();
  const { templates, loading: loadingTemplates } = useEmailTemplates();
  const { save, remove } = useAutomationEmailMutations();
  const toast = useToast();

  const [enabled, setEnabled] = useState(true);
  const [accountId, setAccountId] = useState('');
  const [recipients, setRecipients] = useState<string[]>([]);
  const [sendOn, setSendOn] = useState<EmailSendOn>('Always');
  const [mode, setMode] = useState<ContentMode>('message');
  const [templateId, setTemplateId] = useState('');
  const [subject, setSubject] = useState('');
  const [message, setMessage] = useState('');

  // Carrega o formulário a partir do que está salvo; sem configuração, volta ao formulário em branco.
  useEffect(() => {
    save.reset();
    remove.reset();
    fill(rule);
    // eslint-disable-next-line react-hooks/exhaustive-deps
  }, [automationId, rule]);

  function fill(current: AutomationEmailResponse | null) {
    setEnabled(current?.enabled ?? true);
    setAccountId(current?.accountId ?? '');
    setRecipients(current?.recipients ?? []);
    setSendOn(current?.sendOn ?? 'Always');
    setMode(current?.templateId ? 'template' : 'message');
    setTemplateId(current?.templateId ?? '');
    setSubject(current?.subject ?? '');
    setMessage(current?.message ?? '');
  }

  const ready = !loading && !loadingAccounts && !loadingTemplates;
  const usingTemplate = mode === 'template';
  const valid =
    accountId !== '' &&
    recipients.length > 0 &&
    (usingTemplate ? templateId !== '' : message.trim() !== '');

  async function handleSave() {
    const saved = await save.execute(automationId, {
      enabled,
      accountId,
      recipients,
      sendOn,
      subject: subject.trim() || null,
      templateId: usingTemplate ? templateId : null,
      message: usingTemplate ? null : message,
    });
    if (saved) {
      setRule(saved);
      toast.show('E-mail da automação salvo.', 'success');
    }
  }

  async function handleRemove() {
    const done = await remove.execute(automationId);
    if (done !== null) {
      setRule(null);
      toast.show('Envio de e-mail removido.', 'success');
    }
  }

  return (
    <Card title="E-mail ao terminar">
      {!ready && <Loading />}
      <FormError message={error} />
      {ready && accounts.length === 0 && (
        <Muted>
          Cadastre uma conta de e-mail em <Link to="/email">E-mail</Link> para enviar o resultado
          desta automação por e-mail.
        </Muted>
      )}
      {ready && accounts.length > 0 && (
        <Stack $gap={14}>
          <Row $wrap>
            <Toggle label="Enviar e-mail" checked={enabled} onChange={setEnabled} />
            <span>{enabled ? 'Enviar e-mail quando a execução terminar' : 'Envio desligado'}</span>
            {rule?.lastError ? (
              <Chip tone="err">Último envio falhou</Chip>
            ) : rule?.lastSentAtUtc ? (
              <Chip tone="ok">Enviado {formatDateTime(rule.lastSentAtUtc)}</Chip>
            ) : null}
          </Row>
          {rule?.lastError && <FormError message={rule.lastError} />}
          <FormGrid $min={240}>
            <Select
              label="Conta"
              value={accountId}
              onChange={(event) => setAccountId(event.target.value)}
              options={[
                { value: '', label: 'Escolha a conta…' },
                ...accounts.map((account) => ({ value: account.id, label: account.name })),
              ]}
            />
            <Select
              label="Quando enviar"
              value={sendOn}
              onChange={(event) => setSendOn(event.target.value as EmailSendOn)}
              options={emailSendOnOptions}
            />
          </FormGrid>
          <TagsInput
            label="Destinatários"
            tags={recipients}
            onChange={setRecipients}
            hint="Digite o e-mail e tecle Enter. Até 20 destinatários."
          />
          <Select
            label="Conteúdo"
            value={mode}
            onChange={(event) => setMode(event.target.value as ContentMode)}
            options={[
              { value: 'message', label: 'Mensagem simples (escrita aqui)' },
              { value: 'template', label: 'Usar um modelo cadastrado' },
            ]}
          />
          {usingTemplate ? (
            <Stack $gap={10}>
              <Select
                label="Modelo"
                value={templateId}
                onChange={(event) => setTemplateId(event.target.value)}
                options={[
                  { value: '', label: 'Escolha o modelo…' },
                  ...templates.map((template) => ({ value: template.id, label: template.name })),
                ]}
              />
              {templates.length === 0 && (
                <Muted>
                  Nenhum modelo ainda. Crie um em <Link to="/email">E-mail</Link>.
                </Muted>
              )}
              <Input
                label="Assunto (opcional)"
                value={subject}
                onChange={(event) => setSubject(event.target.value)}
                hint="Em branco usa o assunto do modelo."
              />
            </Stack>
          ) : (
            <Stack $gap={10}>
              <Input
                label="Assunto"
                value={subject}
                onChange={(event) => setSubject(event.target.value)}
                placeholder="{automacao} — {execucao.estado}"
                hint="Em branco usa “{automacao} — {execucao.estado}”."
              />
              <Textarea
                label="Mensagem"
                rows={6}
                value={message}
                onChange={(event) => setMessage(event.target.value)}
                placeholder={'{automacao} terminou: {execucao.estado}\n\n{execucao.resumo}'}
                hint={`Marcadores: ${emailPlaceholders.map((p) => p.token).join('  ')}`}
              />
            </Stack>
          )}
          <FormError message={save.error ?? remove.error} />
          <Row $wrap>
            <Button variant="primary" onClick={handleSave} loading={save.loading} disabled={!valid}>
              Salvar e-mail
            </Button>
            {rule && (
              <Button variant="danger" onClick={handleRemove} loading={remove.loading}>
                Remover
              </Button>
            )}
          </Row>
        </Stack>
      )}
    </Card>
  );
}
