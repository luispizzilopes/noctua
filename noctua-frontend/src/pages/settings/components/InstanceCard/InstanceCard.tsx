import { useState } from 'react';
import {
  Button,
  Card,
  Chip,
  Code,
  ConfirmDialog,
  Modal,
  Muted,
  Stack,
  useToast,
} from '../../../../components/common';
import { useInstance } from '../../../../contexts/InstanceContext';
import { useRotateToken } from '../../../../hooks/useInstanceActions';
import { setToken } from '../../../../services/api/api';
import { Access, AccessText, Facts, Notice } from './InstanceCard.styles';

// Destaca o instalador ("./install.sh", "install.cmd") no texto de aviso vindo do backend.
function withCode(text: string) {
  return text
    .split(/(\.\/install\.sh|install\.cmd)/g)
    .map((part, index) => (index % 2 === 1 ? <Code key={index}>{part}</Code> : part));
}

export function InstanceCard() {
  const { status } = useInstance();
  const rotate = useRotateToken();
  const toast = useToast();
  const [confirming, setConfirming] = useState(false);
  const [newToken, setNewToken] = useState<string | null>(null);

  async function handleRotate() {
    const result = await rotate.execute();
    if (result) {
      // O token novo vale na hora: guarda neste navegador antes de qualquer outra chamada.
      setToken(result.token);
      setNewToken(result.token);
      setConfirming(false);
    }
  }

  async function copyToken() {
    if (!newToken) return;
    try {
      await navigator.clipboard.writeText(newToken);
      toast.show('Token copiado.', 'success');
    } catch {
      toast.show('Não foi possível copiar; selecione o texto manualmente.', 'error');
    }
  }

  const availability = status?.availability;
  const startsWithSystem = availability?.startsWithSystem ?? false;

  return (
    <Card title="Instância">
      {status && (
        <>
          <Facts>
            <dt>Versão</dt>
            <dd>{status.version}</dd>
            <dt>Fuso horário</dt>
            <dd>{status.timeZoneId}</dd>
            <dt>Pasta de dados</dt>
            <dd>
              <Code>{status.dataFolder}</Code>
            </dd>
            <dt>Início com o sistema</dt>
            <dd>
              <Chip tone={startsWithSystem ? 'ok' : 'muted'}>
                {startsWithSystem ? 'Ativo' : 'Desativado'}
              </Chip>
            </dd>
          </Facts>
          {!startsWithSystem && (availability?.warning || availability?.detail) && (
            <Notice $tone="warn">
              {availability.warning && <strong>{withCode(availability.warning)}</strong>}
              {availability.detail && <span>{availability.detail}</span>}
            </Notice>
          )}
        </>
      )}

      <Access>
        <AccessText>
          <strong>Token de acesso</strong>
          <Muted>O token protege o acesso à API e à interface desta instância.</Muted>
        </AccessText>
        <Button
          variant="danger"
          onClick={() => {
            rotate.reset();
            setConfirming(true);
          }}
        >
          Gerar novo token
        </Button>
      </Access>

      {confirming && (
        <ConfirmDialog
          title="Gerar novo token"
          confirmLabel="Gerar novo"
          danger
          loading={rotate.loading}
          error={rotate.error}
          onConfirm={handleRotate}
          onCancel={() => setConfirming(false)}
        >
          O token atual deixa de valer na hora, inclusive nas conexões abertas. Outros navegadores
          ou clientes precisarão do novo token.
        </ConfirmDialog>
      )}

      {newToken && (
        <Modal
          title="Novo token"
          onClose={() => setNewToken(null)}
          actions={
            <>
              <Button onClick={copyToken}>Copiar</Button>
              <Button variant="primary" onClick={() => setNewToken(null)}>
                Pronto
              </Button>
            </>
          }
        >
          <Stack $gap={8}>
            <Muted>
              Ele aparece só desta vez; o Noctua guarda apenas o hash. Já está guardado neste
              navegador.
            </Muted>
            <Code>{newToken}</Code>
          </Stack>
        </Modal>
      )}
    </Card>
  );
}
