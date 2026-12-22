import { useMemo, useState } from 'react';
import {
  Button,
  ConfirmDialog,
  FormError,
  Input,
  Modal,
  Muted,
  Stack,
  Textarea,
} from '../../../../../components/common';
import { useHttpPreview } from '../../../../../hooks/useHttpStep';
import type { HttpPreviewResult } from '../../../../../services/httpStep/httpStepService';
import type { StepDocument, StepHttp, VariableDocument } from '../../../../../types/automation';
import { hostOfUrl } from '../../../../../utils/httpHosts';
import { ResultBox, StatusLine } from './StepHttpForm.styles';

interface HttpPreviewModalProps {
  http: StepHttp;
  step: StepDocument;
  steps: StepDocument[];
  variables: VariableDocument[];
  onClose: () => void;
}

const RESERVED = new Set(['item', 'data', 'hora', 'etapas', 'segredos']);

// Tudo o que a requisição cita e precisa de um valor de exemplo: variáveis, {item} e o retorno de etapas anteriores.
function needsOf(http: StepHttp) {
  const text = [
    http.url,
    ...http.headers.flatMap((pair) => [pair.name, pair.value]),
    ...http.query.flatMap((pair) => [pair.name, pair.value]),
    http.body?.text ?? '',
    ...(http.body?.form ?? []).flatMap((pair) => [pair.name, pair.value]),
  ].join('\n');

  const variables = [...text.matchAll(/\{([a-z][a-z0-9_]*)\}/g)]
    .map((match) => match[1])
    .filter((name) => !RESERVED.has(name));
  const stepKeys = [...text.matchAll(/\{etapas\.([a-z][a-z0-9_]*)/g)].map((match) => match[1]);
  return {
    variables: [...new Set(variables)],
    stepKeys: [...new Set(stepKeys)],
    item: text.includes('{item}'),
  };
}

// "Testar requisição" (RN-H14): envia com dados de exemplo, sem salvar a etapa e sem criar execução. Fora de GET pede confirmação
// com método e host. Request e response voltam mascarados (segredos e headers sensíveis).
export function HttpPreviewModal({ http, step, steps, variables, onClose }: HttpPreviewModalProps) {
  const needs = useMemo(() => needsOf(http), [http]);
  const [values, setValues] = useState<Record<string, string>>(() =>
    Object.fromEntries(
      needs.variables.map((name) => [
        name,
        variables.find((v) => v.name === name)?.defaultValue ?? '',
      ]),
    ),
  );
  const [outputs, setOutputs] = useState<Record<string, string>>(() =>
    Object.fromEntries(needs.stepKeys.map((key) => [key, '{\n  "corpo": {}\n}'])),
  );
  const [item, setItem] = useState('');
  const [sampleError, setSampleError] = useState<string | null>(null);
  const [confirming, setConfirming] = useState(false);
  const [result, setResult] = useState<HttpPreviewResult | null>(null);
  const preview = useHttpPreview();

  const target = hostOfUrl(http.url);
  const hostLabel = target ? `${target.host}:${target.port}` : 'o host da URL';

  function start() {
    if (http.method !== 'Get') setConfirming(true);
    else void send(false);
  }

  async function send(confirmed: boolean) {
    setConfirming(false);
    setSampleError(null);

    const stepSamples: Record<string, unknown> = {};
    for (const key of needs.stepKeys) {
      try {
        stepSamples[key] = JSON.parse(outputs[key] || '{}');
      } catch {
        setSampleError(`O retorno de exemplo de "${key}" não é um JSON válido.`);
        return;
      }
    }

    setResult(null);
    const sent = await preview.execute({
      http,
      variables: values,
      steps: stepSamples,
      item: needs.item ? item : null,
      confirmed,
    });
    if (sent) setResult(sent);
  }

  const knownStep = (key: string) => steps.find((other) => other.key === key)?.name || key;

  return (
    <>
      <Modal
        title={`Testar requisição — ${step.name || step.key}`}
        onClose={onClose}
        wide
        actions={
          <>
            <Button onClick={onClose}>Fechar</Button>
            <Button variant="primary" loading={preview.loading} onClick={start}>
              Enviar teste
            </Button>
          </>
        }
      >
        <Stack $gap={12}>
          <Muted>
            Envia a requisição agora, com os dados de exemplo abaixo, sem salvar a etapa nem criar
            execução. Obedece à lista de hosts permitidos e aos mesmos limites da etapa.
          </Muted>

          {needs.variables.map((name) => (
            <Input
              key={name}
              label={`Variável {${name}}`}
              value={values[name] ?? ''}
              onChange={(event) => setValues({ ...values, [name]: event.target.value })}
            />
          ))}
          {needs.item && (
            <Input
              label="Valor de {item}"
              value={item}
              onChange={(event) => setItem(event.target.value)}
            />
          )}
          {needs.stepKeys.map((key) => (
            <Textarea
              key={key}
              label={`Retorno de exemplo de ${knownStep(key)} (JSON)`}
              rows={4}
              value={outputs[key] ?? ''}
              onChange={(event) => setOutputs({ ...outputs, [key]: event.target.value })}
              hint={`Usado em {etapas.${key}.…}.`}
            />
          ))}

          <FormError message={sampleError ?? preview.error} />

          {result?.request && (
            <ResultBox aria-label="Requisição enviada">
              <strong>
                {result.request.method} {result.request.url}
              </strong>
              {result.request.headers.map((header) => (
                <code key={header.name}>
                  {header.name}: {header.value}
                </code>
              ))}
              {result.request.body && <pre>{result.request.body}</pre>}
            </ResultBox>
          )}

          {result?.failure && (
            <ResultBox aria-label="Falha da requisição">
              <StatusLine $ok={false}>Não foi enviada ou não obteve resposta</StatusLine>
              <span>{result.failure.message}</span>
            </ResultBox>
          )}

          {result?.response && (
            <ResultBox aria-label="Resposta recebida">
              <StatusLine $ok={result.response.accepted}>
                {result.response.status} · {result.response.durationMs} ms
                {result.response.accepted ? '' : ' — fora do critério de sucesso da etapa'}
              </StatusLine>
              {result.response.headers.map((header) => (
                <code key={header.name}>
                  {header.name}: {header.value}
                </code>
              ))}
              <pre>{result.response.body}</pre>
              {result.response.truncated && <Muted>O corpo foi cortado na prévia.</Muted>}
            </ResultBox>
          )}
        </Stack>
      </Modal>

      {confirming && (
        <ConfirmDialog
          title="Enviar a requisição?"
          confirmLabel={`Enviar ${http.method.toUpperCase()}`}
          danger
          onConfirm={() => void send(true)}
          onCancel={() => setConfirming(false)}
        >
          Isto envia um {http.method.toUpperCase()} para {hostLabel} e pode ter efeito no serviço de
          destino.
        </ConfirmDialog>
      )}
    </>
  );
}
