import { useState } from 'react';
import { Link } from 'react-router-dom';
import { FlaskConical, ShieldAlert, TriangleAlert } from 'lucide-react';
import {
  Button,
  Callout,
  FormGrid,
  Input,
  Muted,
  Row,
  Select,
  Stack,
  Tabs,
  Textarea,
  Toggle,
} from '../../../../../components/common';
import { useHttpHosts } from '../../../../../hooks/useSettings';
import {
  emptyHttp,
  type HttpBody,
  type HttpBodyKind,
  type HttpVerb,
  type StepDocument,
  type StepHttp,
  type VariableDocument,
} from '../../../../../types/automation';
import { isBlockedDestination } from '../../../../../utils/httpHosts';
import { HttpPairsEditor } from './HttpPairsEditor';
import { HttpPreviewModal } from './HttpPreviewModal';
import { SecretPicker, secretReference } from './SecretPicker';
import { ErrorItems, RequestLine } from './StepHttpForm.styles';

interface StepHttpFormProps {
  step: StepDocument;
  steps: StepDocument[];
  variables: VariableDocument[];
  /** Erros da última gravação desta etapa por caminho ("http.url", "http"…). */
  errors?: Record<string, string>;
  onChange: (patch: Partial<StepDocument>) => void;
  /** Etapa de polling: edita esta requisição (inicial ou consulta) em vez de `step.http`. */
  value?: StepHttp;
  onValueChange?: (next: StepHttp) => void;
  /** Prefixo dos erros desta requisição ("http" por padrão; "polling.poll", "polling.initial"). */
  path?: string;
  /** Sem "Testar requisição": a consulta depende de `{requisicao.*}`, que a prévia não tem. */
  withPreview?: boolean;
}

type RequestTab = 'headers' | 'params' | 'body';

const METHODS: { value: HttpVerb; label: string }[] = [
  { value: 'Get', label: 'GET' },
  { value: 'Post', label: 'POST' },
  { value: 'Put', label: 'PUT' },
  { value: 'Patch', label: 'PATCH' },
  { value: 'Delete', label: 'DELETE' },
];

const BODY_KINDS = [
  { value: 'None', label: 'Sem body' },
  { value: 'Json', label: 'JSON' },
  { value: 'Text', label: 'Texto' },
  { value: 'Form', label: 'Formulário (x-www-form-urlencoded)' },
];

const parseStatuses = (text: string): number[] =>
  text
    .split(/[\s,;]+/)
    .filter(Boolean)
    .map(Number)
    .filter((value) => Number.isInteger(value));

// A etapa HTTP não chama o Claude: envia a requisição abaixo e entrega status, cabeçalhos e corpo da resposta como retorno (RN-H01, RN-H08).
export function StepHttpForm({
  step,
  steps,
  variables,
  errors = {},
  onChange,
  value,
  onValueChange,
  path = 'http',
  withPreview = true,
}: StepHttpFormProps) {
  const http: StepHttp = value ?? step.http ?? emptyHttp();
  const { hosts } = useHttpHosts();
  const [tab, setTab] = useState<RequestTab>('headers');
  const [statusText, setStatusText] = useState((http.acceptedStatuses ?? []).join(', '));
  const [previewing, setPreviewing] = useState(false);

  const set = (patch: Partial<StepHttp>) =>
    onValueChange
      ? onValueChange({ ...http, ...patch })
      : onChange({ http: { ...http, ...patch } });
  const body = http.body ?? null;
  const bodyKind = body?.kind ?? 'None';
  const blocked = isBlockedDestination(http.url, hosts);
  const unsafeToRepeat = http.method === 'Post' || http.method === 'Patch';

  function changeBodyKind(kind: string) {
    if (kind === 'None') return set({ body: null });
    const next: HttpBody =
      kind === 'Form'
        ? { kind: 'Form', form: body?.form ?? [], text: null }
        : { kind: kind as HttpBodyKind, text: body?.text ?? '', form: null };
    set({ body: next });
  }

  // Erros que não têm um campo próprio abaixo (referência a campo inexistente, cabeçalho inválido…) vão numa lista.
  const claimed = new Set([
    `${path}.url`,
    `${path}.method`,
    `${path}.timeoutSeconds`,
    `${path}.acceptedStatuses`,
  ]);
  const others = Object.entries(errors).filter(
    ([key]) => (key === path || key.startsWith(`${path}.`)) && !claimed.has(key),
  );

  return (
    <Stack $gap={12}>
      <RequestLine>
        <Select
          label="Método"
          value={http.method}
          options={METHODS}
          error={errors[`${path}.method`]}
          onChange={(event) => set({ method: event.target.value as HttpVerb })}
        />
        <Input
          label="URL"
          value={http.url}
          placeholder="https://api.exemplo.com/jobs/{etapas.criar.corpo.id}"
          error={errors[`${path}.url`]}
          onChange={(event) => set({ url: event.target.value })}
          hint="http ou https. Aceita {variavel}, {item} e {etapas.chave.campo}."
        />
      </RequestLine>

      {others.length > 0 && (
        <ErrorItems role="alert">
          {others.map(([path, message]) => (
            <li key={path}>{message}</li>
          ))}
        </ErrorItems>
      )}

      {!http.verifyTls && (
        <Callout icon={ShieldAlert} title="Validação do certificado TLS desligada">
          Esta etapa aceita qualquer certificado, inclusive de um servidor falso. Use só em
          ambientes de teste.
        </Callout>
      )}
      {blocked && (
        <Callout icon={TriangleAlert} title="Destino fora da lista de hosts permitidos">
          {blocked} é de rede interna e hoje seria bloqueado na execução. Libere o host em{' '}
          <Link to="/settings">Configurações</Link> antes de ativar.
        </Callout>
      )}

      <Tabs
        items={[
          {
            id: 'headers',
            label: `Headers${http.headers.length ? ` (${http.headers.length})` : ''}`,
          },
          { id: 'params', label: `Params${http.query.length ? ` (${http.query.length})` : ''}` },
          { id: 'body', label: 'Body' },
        ]}
        active={tab}
        onChange={(id) => setTab(id as RequestTab)}
      />

      {tab === 'headers' && (
        <HttpPairsEditor
          noun="Header"
          pairs={http.headers}
          namePlaceholder="Authorization"
          valuePlaceholder="Bearer …"
          onChange={(headers) => set({ headers })}
        />
      )}
      {tab === 'params' && (
        <HttpPairsEditor
          noun="Parâmetro"
          pairs={http.query}
          namePlaceholder="tema"
          valuePlaceholder="{tema}"
          onChange={(query) => set({ query })}
        />
      )}
      {tab === 'body' && (
        <Stack $gap={10}>
          {http.method === 'Get' ? (
            <Muted>O método GET não aceita body.</Muted>
          ) : (
            <>
              <Select
                label="Formato do body"
                value={bodyKind}
                options={BODY_KINDS}
                onChange={(event) => changeBodyKind(event.target.value)}
              />
              {(bodyKind === 'Json' || bodyKind === 'Text') && (
                <>
                  <Textarea
                    label="Conteúdo"
                    rows={8}
                    value={body?.text ?? ''}
                    placeholder={
                      bodyKind === 'Json' ? '{ "tema": "{tema}" }' : 'Texto enviado como está'
                    }
                    onChange={(event) =>
                      set({ body: { kind: bodyKind, text: event.target.value, form: null } })
                    }
                  />
                  <div>
                    <SecretPicker
                      label="Inserir segredo no body"
                      onPick={(name) =>
                        set({
                          body: {
                            kind: bodyKind,
                            text: `${body?.text ?? ''}${secretReference(name)}`,
                            form: null,
                          },
                        })
                      }
                    />
                  </div>
                </>
              )}
              {bodyKind === 'Form' && (
                <HttpPairsEditor
                  noun="Campo"
                  pairs={body?.form ?? []}
                  namePlaceholder="campo"
                  valuePlaceholder="valor"
                  onChange={(form) => set({ body: { kind: 'Form', form, text: null } })}
                />
              )}
            </>
          )}
        </Stack>
      )}

      <FormGrid $min={180}>
        <Input
          label="Status aceitos"
          value={statusText}
          placeholder="200, 201, 404"
          error={errors[`${path}.acceptedStatuses`]}
          onChange={(event) => {
            setStatusText(event.target.value);
            set({ acceptedStatuses: parseStatuses(event.target.value) });
          }}
          hint="Em branco: qualquer 2xx (RN-H06). Outro status falha a etapa."
        />
        <Input
          label="Timeout (s)"
          type="number"
          min={1}
          max={300}
          value={http.timeoutSeconds}
          error={errors[`${path}.timeoutSeconds`]}
          onChange={(event) => set({ timeoutSeconds: Number(event.target.value) || 30 })}
          hint="Padrão 30 s; máximo 5 min (RN-H05)."
        />
      </FormGrid>

      <Stack $gap={8}>
        <Row>
          <Toggle
            label="Validar o certificado TLS"
            checked={http.verifyTls}
            onChange={(verifyTls) => set({ verifyTls })}
          />
          Validar o certificado TLS do servidor (recomendado)
        </Row>
        <Row>
          <Toggle
            label="Guardar o corpo da resposta"
            checked={http.storeBody}
            onChange={(storeBody) => set({ storeBody })}
          />
          Guardar o corpo da resposta no histórico (mascarado; RN-H09)
        </Row>
        {unsafeToRepeat && (
          <Row>
            <Toggle
              label="Repetir também em falha temporária"
              checked={http.retryNonIdempotent}
              onChange={(retryNonIdempotent) => set({ retryNonIdempotent })}
            />
            Repetir {http.method.toUpperCase()} em falha temporária, com Idempotency-Key (RN-H07)
          </Row>
        )}
      </Stack>

      {withPreview && (
        <div>
          <Button onClick={() => setPreviewing(true)} disabled={!http.url.trim()}>
            <FlaskConical size={14} /> Testar requisição
          </Button>
        </div>
      )}

      {withPreview && previewing && (
        <HttpPreviewModal
          http={http}
          step={step}
          steps={steps}
          variables={variables}
          onClose={() => setPreviewing(false)}
        />
      )}
    </Stack>
  );
}
