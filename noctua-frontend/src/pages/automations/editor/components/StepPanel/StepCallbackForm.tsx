import { useState } from 'react';
import { Copy, PhoneIncoming, ShieldAlert, Timer, TriangleAlert } from 'lucide-react';
import {
  Button,
  Callout,
  Input,
  Muted,
  Row,
  Select,
  Stack,
  Toggle,
  useToast,
} from '../../../../../components/common';
import { useSecrets } from '../../../../../hooks/useSecrets';
import { useCallbackSettings } from '../../../../../hooks/useSettings';
import {
  CALLBACK_LIMITS,
  CALLBACK_PATH,
  emptyCallback,
  type CallbackOnExpire,
  type CallbackSender,
  type CallbackSenderKind,
  type Condition,
  type StepCallback,
  type StepDocument,
  type VariableDocument,
} from '../../../../../types/automation';
import { PollConditionsEditor } from './PollConditionsEditor';
import { StepHttpForm } from './StepHttpForm';
import { ErrorItems, InsertRow, LimitsGrid } from './StepHttpForm.styles';
import { describeTotalDeadline } from './StepPollingForm';

interface StepCallbackFormProps {
  step: StepDocument;
  steps: StepDocument[];
  variables: VariableDocument[];
  /** Erros da última gravação desta etapa por caminho ("callback.deadlineMinutes", "callback.request.url"…). */
  errors?: Record<string, string>;
  /** Máximo de itens da repetição em que a etapa está, para o aviso do prazo total (RN-H41). */
  maxRepeatItems?: number;
  onChange: (patch: Partial<StepDocument>) => void;
}

const ON_EXPIRE: { value: CallbackOnExpire; label: string }[] = [
  { value: 'Expire', label: 'Expirar a execução' },
  { value: 'Continue', label: 'Seguir com "sem resposta"' },
];

const SENDER_KINDS: { value: CallbackSenderKind; label: string }[] = [
  { value: 'HmacSha256', label: 'Assinatura HMAC-SHA256 do corpo' },
  { value: 'SharedSecret', label: 'Segredo compartilhado no header' },
];

const MARKERS = ['{callback.url}', '{callback.token}'];

const requestTexts = (request: StepCallback['request']): string[] => [
  request.url,
  ...request.query.flatMap((pair) => [pair.name, pair.value]),
  ...request.headers.flatMap((pair) => [pair.name, pair.value]),
  request.body?.text ?? '',
  ...(request.body?.form ?? []).flatMap((pair) => [pair.name, pair.value]),
];

export const usesCallbackMarker = (request: StepCallback['request']): boolean =>
  requestTexts(request).some((text) => MARKERS.some((marker) => text.includes(marker)));

// O endereço de exemplo que o serviço vai chamar: a URL pública base, se houver, senão o endereço local (RN-H37).
export const exampleCallbackUrl = (baseUrl: string): string =>
  `${baseUrl.replace(/\/+$/, '')}${CALLBACK_PATH}<token>`;

// A etapa HTTP com callback não chama o Claude: envia a requisição, espera o serviço chamar de volta o endereço de uso único e
// usa o corpo recebido como retorno (RN-H29 a RN-H35). Entre as duas coisas a execução fica Aguardando, sem ocupar vaga.
export function StepCallbackForm({
  step,
  steps,
  variables,
  errors = {},
  maxRepeatItems,
  onChange,
}: StepCallbackFormProps) {
  const toast = useToast();
  const { settings } = useCallbackSettings();
  const { secrets } = useSecrets();
  const [copied, setCopied] = useState(false);

  const callback: StepCallback = step.callback ?? emptyCallback();
  const set = (patch: Partial<StepCallback>) => onChange({ callback: { ...callback, ...patch } });
  const sender = callback.sender ?? null;
  const setSender = (patch: Partial<CallbackSender>) =>
    set({ sender: { ...(sender as CallbackSender), ...patch } });

  const deadline = callback.deadlineMinutes;
  const marked = usesCallbackMarker(callback.request);
  const publicUrl = settings?.publicBaseUrl ?? null;
  const example = exampleCallbackUrl(
    publicUrl ?? settings?.localBaseUrl ?? 'http://127.0.0.1:15000',
  );

  const numberField = (key: 'deadlineMinutes' | 'maxExtensions', value: string) =>
    set({ [key]: value === '' ? 0 : Number(value) } as Partial<StepCallback>);

  const claimed = new Set([
    'callback.deadlineMinutes',
    'callback.maxExtensions',
    'callback.onExpire',
    'callback.sender.kind',
    'callback.sender.header',
    'callback.sender.secretName',
  ]);
  const others = Object.entries(errors).filter(
    ([path]) => (path === 'callback' || path.startsWith('callback.failure')) && !claimed.has(path),
  );

  const deadlineError =
    errors['callback.deadlineMinutes'] ??
    (deadline > CALLBACK_LIMITS.maxDeadlineMinutes ? 'O prazo máximo é de 30 dias.' : undefined);
  const extensionsError =
    errors['callback.maxExtensions'] ??
    (callback.maxExtensions > CALLBACK_LIMITS.maxExtensions
      ? `O limite de prorrogações vai de 0 a ${CALLBACK_LIMITS.maxExtensions}.`
      : undefined);

  // Acrescenta o marcador ao body (JSON ou texto); sem body, nasce um JSON com o endereço.
  function insertMarker(marker: string) {
    const body = callback.request.body;
    if (!body || body.kind === 'Form') {
      set({
        request: {
          ...callback.request,
          method: callback.request.method === 'Get' ? 'Post' : callback.request.method,
          body: { kind: 'Json', text: `{ "callback": "${marker}" }`, form: null },
        },
      });
      return;
    }

    set({
      request: { ...callback.request, body: { ...body, text: `${body.text ?? ''}${marker}` } },
    });
  }

  async function copyExample() {
    try {
      await navigator.clipboard.writeText(example);
      setCopied(true);
      window.setTimeout(() => setCopied(false), 1800);
    } catch {
      toast.show('Não foi possível copiar. Selecione o texto e copie manualmente.', 'error');
    }
  }

  return (
    <Stack $gap={14}>
      <Muted>
        A etapa não chama o Claude. Envia a requisição e espera o serviço chamar de volta um
        endereço de uso único; o corpo recebido é o retorno da etapa (RN-H29). Enquanto espera, a
        execução fica Aguardando e não ocupa vaga.
      </Muted>

      {others.length > 0 && (
        <ErrorItems role="alert">
          {others.map(([path, message]) => (
            <li key={path}>{message}</li>
          ))}
        </ErrorItems>
      )}

      <Stack $gap={8}>
        <strong>Requisição inicial</strong>
        <StepHttpForm
          step={step}
          steps={steps}
          variables={variables}
          errors={errors}
          onChange={onChange}
          value={callback.request}
          onValueChange={(request) => set({ request })}
          path="callback.request"
          withPreview={false}
        />

        <Stack $gap={6}>
          <Muted>
            O endereço do callback e o token só existem nesta requisição. Insira um no corpo:
          </Muted>
          <InsertRow>
            {MARKERS.map((marker) => (
              <Button
                key={marker}
                size="sm"
                aria-label={`Inserir ${marker} no corpo`}
                onClick={() => insertMarker(marker)}
              >
                {marker}
              </Button>
            ))}
          </InsertRow>
        </Stack>

        <Row $wrap $gap={8}>
          <span>Endereço de exemplo:</span>
          <code aria-label="Endereço de exemplo do callback">{example}</code>
          <Button size="sm" aria-label="Copiar endereço de exemplo" onClick={copyExample}>
            <Copy size={13} /> {copied ? 'Copiado' : 'Copiar'}
          </Button>
        </Row>

        {!marked && (
          <Callout icon={TriangleAlert} title="Nenhum marcador do callback na requisição">
            O serviço precisa já ter o callback configurado: sem <code>{'{callback.url}'}</code> nem{' '}
            <code>{'{callback.token}'}</code>, o Noctua não consegue dizer a ele para onde chamar.
          </Callout>
        )}
        {!publicUrl && (
          <Callout icon={PhoneIncoming} title="Sem URL pública configurada">
            O endereço do callback é o da própria máquina, que serviços externos não alcançam.
            Informe a URL do seu túnel em Configurações ou use o polling para serviços externos.
          </Callout>
        )}
      </Stack>

      <Stack $gap={8}>
        <strong>Validação do remetente (opcional)</strong>
        <Row>
          <Toggle
            label="Validar o remetente"
            checked={!!sender}
            onChange={(on) =>
              set({
                sender: on ? { kind: 'HmacSha256', header: 'X-Signature', secretName: '' } : null,
              })
            }
          />
          Exigir uma assinatura ou segredo no callback (só o nome do segredo vai na automação; o
          valor fica no cofre)
        </Row>
        {sender ? (
          <LimitsGrid>
            <Select
              label="Forma de validação"
              value={sender.kind}
              options={SENDER_KINDS}
              error={errors['callback.sender.kind']}
              onChange={(event) => setSender({ kind: event.target.value as CallbackSenderKind })}
            />
            <Input
              label="Header que o serviço envia"
              value={sender.header}
              error={errors['callback.sender.header']}
              onChange={(event) => setSender({ header: event.target.value })}
              hint={
                sender.kind === 'HmacSha256'
                  ? 'Assinatura HMAC-SHA256 do corpo em hexadecimal; o prefixo sha256= é opcional.'
                  : 'O valor do header precisa ser igual ao segredo.'
              }
            />
            <Select
              label="Segredo do cofre"
              value={sender.secretName}
              placeholder={secrets.length === 0 ? 'Sem segredos cadastrados' : 'Escolha um segredo'}
              disabled={secrets.length === 0}
              error={errors['callback.sender.secretName']}
              options={secrets.map((secret) => ({ value: secret.name, label: secret.name }))}
              onChange={(event) => setSender({ secretName: event.target.value })}
            />
          </LimitsGrid>
        ) : (
          <Callout icon={ShieldAlert} title="Sem validação do remetente">
            Quem tiver o endereço do callback pode forjar o resultado. Recomendamos validar o
            remetente sempre que o serviço oferecer assinatura ou um segredo.
          </Callout>
        )}
      </Stack>

      <Stack $gap={8}>
        <strong>Condição de falha (qualquer uma, opcional)</strong>
        <PollConditionsEditor
          noun="Condição de falha"
          conditions={callback.failure}
          errors={errors}
          path="callback.failure"
          fieldPlaceholder="corpo.status"
          valuePlaceholder="failed"
          onChange={(failure: Condition[]) => set({ failure })}
        />
        <Muted>
          Use <code>corpo.campo</code>, <code>cabecalhos.nome</code> ou <code>query.nome</code> do
          que o serviço enviar. Se uma for verdadeira, a etapa falha de vez em vez de concluir
          (RN-H34).
        </Muted>
      </Stack>

      <LimitsGrid>
        <Input
          label="Prazo para o serviço chamar (min)"
          type="number"
          min={1}
          value={deadline || ''}
          error={deadlineError}
          onChange={(event) => numberField('deadlineMinutes', event.target.value)}
          hint="Padrão 24 h (1440); máximo 30 dias. Conta da requisição aceita (RN-H32)."
        />
        <Select
          label="Ao vencer o prazo"
          value={callback.onExpire}
          options={ON_EXPIRE}
          error={errors['callback.onExpire']}
          onChange={(event) => set({ onExpire: event.target.value as CallbackOnExpire })}
        />
        <Input
          label="Prorrogações permitidas"
          type="number"
          min={0}
          max={CALLBACK_LIMITS.maxExtensions}
          value={callback.maxExtensions}
          error={extensionsError}
          onChange={(event) => numberField('maxExtensions', event.target.value)}
          hint="Padrão 3; de 0 a 10. Você prorroga na tela da execução."
        />
      </LimitsGrid>

      <Row>
        <Toggle
          label="Guardar o corpo recebido inteiro"
          checked={callback.storeBody}
          onChange={(storeBody) => set({ storeBody })}
        />
        Guardar o corpo inteiro no retorno (mascarado, com teto e sujeito à retenção do log)
      </Row>

      {step.repeat && deadline > 0 && (
        <Callout icon={Timer} title="Prazo total da repetição">
          {maxRepeatItems
            ? `Com até ${maxRepeatItems} itens em sequência, a execução pode esperar até ${describeTotalDeadline(deadline, maxRepeatItems)} (itens × prazo).`
            : `Cada item espera o próprio callback, em sequência: a execução pode esperar até itens × ${describeTotalDeadline(deadline, 1)}.`}
        </Callout>
      )}
    </Stack>
  );
}
