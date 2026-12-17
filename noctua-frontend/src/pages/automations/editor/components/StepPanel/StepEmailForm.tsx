import { Link } from 'react-router-dom';
import {
  FormGrid,
  Input,
  Muted,
  Select,
  Stack,
  TagsInput,
  Textarea,
} from '../../../../../components/common';
import { useEmailAccounts, useEmailTemplates } from '../../../../../hooks/useEmail';
import { NO_ACCOUNT, type StepDocument, type StepEmail } from '../../../../../types/automation';

type ContentMode = 'message' | 'template';

interface StepEmailFormProps {
  step: StepDocument;
  onChange: (patch: Partial<StepDocument>) => void;
}

// Uma etapa de e-mail não chama o Claude: monta a mensagem com o resultado das etapas anteriores e envia pela conta escolhida.
export function StepEmailForm({ step, onChange }: StepEmailFormProps) {
  const { accounts } = useEmailAccounts();
  const { templates } = useEmailTemplates();
  const email: StepEmail = step.email ?? { accountId: NO_ACCOUNT, recipients: [] };
  const mode: ContentMode = email.templateId ? 'template' : 'message';

  const setEmail = (patch: Partial<StepEmail>) => onChange({ email: { ...email, ...patch } });

  // Modelo e mensagem simples são exclusivos: trocar de um para o outro limpa o que sobrou.
  function changeMode(next: ContentMode) {
    if (next === 'template') {
      onChange({
        instruction: '',
        email: { ...email, templateId: templates[0]?.id ?? NO_ACCOUNT },
      });
    } else {
      onChange({ email: { ...email, templateId: null } });
    }
  }

  return (
    <Stack $gap={12}>
      {accounts.length === 0 && (
        <Muted>
          Nenhuma conta de e-mail cadastrada. Cadastre uma em <Link to="/email">E-mail</Link>.
        </Muted>
      )}
      <FormGrid $min={220}>
        <Select
          label="Conta"
          value={email.accountId}
          onChange={(event) => setEmail({ accountId: event.target.value })}
          options={[
            { value: NO_ACCOUNT, label: 'Escolha a conta…' },
            ...accounts.map((account) => ({ value: account.id, label: account.name })),
          ]}
        />
        <Select
          label="Conteúdo"
          value={mode}
          onChange={(event) => changeMode(event.target.value as ContentMode)}
          options={[
            { value: 'message', label: 'Mensagem simples (escrita aqui)' },
            { value: 'template', label: 'Usar um modelo cadastrado' },
          ]}
        />
      </FormGrid>
      <TagsInput
        label="Destinatários"
        tags={email.recipients}
        onChange={(recipients) => setEmail({ recipients })}
        hint="Digite o e-mail e tecle Enter. Até 20 destinatários."
      />
      {mode === 'template' ? (
        <Select
          label="Modelo"
          value={email.templateId ?? ''}
          onChange={(event) => setEmail({ templateId: event.target.value || NO_ACCOUNT })}
          options={[
            { value: NO_ACCOUNT, label: 'Escolha o modelo…' },
            ...templates.map((template) => ({ value: template.id, label: template.name })),
          ]}
        />
      ) : (
        <Textarea
          label="Mensagem"
          rows={8}
          value={step.instruction}
          onChange={(event) => onChange({ instruction: event.target.value })}
          hint="Aceita {variáveis} da automação, {item} e o resultado de etapas anteriores, como {etapas.pesquisa.resumo}. Segredos não entram em e-mail."
        />
      )}
      <Input
        label={mode === 'template' ? 'Assunto (opcional)' : 'Assunto'}
        value={email.subject ?? ''}
        onChange={(event) => setEmail({ subject: event.target.value || null })}
        hint={
          mode === 'template'
            ? 'Em branco usa o assunto do modelo.'
            : 'Em branco usa “nome da automação — nome da etapa”.'
        }
      />
    </Stack>
  );
}
