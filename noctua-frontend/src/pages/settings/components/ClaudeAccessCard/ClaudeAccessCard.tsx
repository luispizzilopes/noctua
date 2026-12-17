import { useState, type FormEvent } from 'react';
import {
  Button,
  Card,
  Chip,
  FormError,
  Input,
  Muted,
  Row,
  Stack,
} from '../../../../components/common';
import { useInstance } from '../../../../contexts/InstanceContext';
import { useTestModel } from '../../../../hooks/useInstanceActions';

const ACCESS_LABEL = {
  Account: 'Conta do Claude Code',
  ApiKey: 'Chave de API (ANTHROPIC_API_KEY)',
} as const;

export function ClaudeAccessCard() {
  const { status, loading, reload } = useInstance();
  const test = useTestModel();
  const [model, setModel] = useState('');
  const [result, setResult] = useState<{
    accepted: boolean;
    message: string;
    effectiveModel: string | null;
  } | null>(null);
  const claude = status?.claudeCode;

  async function handleTest(event: FormEvent) {
    event.preventDefault();
    setResult(null);
    const response = await test.execute(model.trim());
    if (response) setResult(response);
  }

  return (
    <Card
      title="Acesso ao Claude"
      actions={
        <Button size="sm" onClick={reload} disabled={loading}>
          Verificar de novo
        </Button>
      }
    >
      <Stack $gap={12}>
        <Muted>
          O Noctua usa o Claude Code instalado e autenticado nesta máquina. Ele nunca pede, lê ou
          guarda as credenciais da sua conta.
        </Muted>
        {claude && (
          <Row $wrap>
            <Chip tone={claude.installed ? 'ok' : 'err'}>
              {claude.installed ? 'Instalado' : 'Não instalado'}
            </Chip>
            {claude.version && <Chip>Versão {claude.version}</Chip>}
            <Chip tone="info">{ACCESS_LABEL[claude.accessMode] ?? claude.accessMode}</Chip>
            <Chip tone={claude.ready ? 'ok' : 'warn'}>
              {claude.ready ? 'Pronto' : 'Sem acesso'}
            </Chip>
          </Row>
        )}
        {claude?.message && <Muted>{claude.message}</Muted>}
        <form onSubmit={handleTest}>
          <Stack $gap={8}>
            <Input
              label="Testar um modelo"
              placeholder="ex.: sonnet, opus"
              value={model}
              onChange={(event) => setModel(event.target.value)}
              hint="Faz uma chamada mínima ao Claude Code e consome um pouco do seu uso."
            />
            <Row>
              <Button type="submit" loading={test.loading} disabled={!model.trim()}>
                Testar modelo
              </Button>
              {result && (
                <Chip tone={result.accepted ? 'ok' : 'err'}>
                  {result.accepted ? 'Aceito' : 'Recusado'}
                </Chip>
              )}
            </Row>
            {result && (
              <Muted>
                {result.message}
                {result.effectiveModel ? ` (modelo efetivo: ${result.effectiveModel})` : ''}
              </Muted>
            )}
            <FormError message={test.error} />
          </Stack>
        </form>
      </Stack>
    </Card>
  );
}
