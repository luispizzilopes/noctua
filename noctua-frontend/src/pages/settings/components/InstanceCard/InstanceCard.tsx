import { useState } from 'react';
import {
  Button,
  Card,
  Chip,
  Code,
  ConfirmDialog,
  Modal,
  Muted,
  Row,
  Stack,
  useToast,
} from '../../../../components/common';
import { useInstance } from '../../../../contexts/InstanceContext';
import { useRotateToken } from '../../../../hooks/useInstanceActions';
import { setToken } from '../../../../services/api/api';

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

  return (
    <Card title="Instância">
      <Stack $gap={12}>
        {status && (
          <Stack $gap={4}>
            <Row $wrap>
              <Chip>Versão {status.version}</Chip>
              <Chip>Fuso {status.timeZoneId}</Chip>
              <Chip tone={status.availability?.startsWithSystem ? 'ok' : 'muted'}>
                {status.availability?.startsWithSystem
                  ? 'Inicia com o sistema'
                  : 'Não inicia com o sistema'}
              </Chip>
            </Row>
            <Muted>
              Dados em <Code>{status.dataFolder}</Code>
            </Muted>
            {status.availability?.warning && <Muted>{status.availability.warning}</Muted>}
            {status.availability?.detail && !status.availability.startsWithSystem && (
              <Muted>{status.availability.detail}</Muted>
            )}
          </Stack>
        )}
        <div>
          <Muted>O token protege o acesso à API e à interface desta instância.</Muted>
          <div>
            <Button
              variant="danger"
              onClick={() => {
                rotate.reset();
                setConfirming(true);
              }}
            >
              Gerar novo token
            </Button>
          </div>
        </div>
      </Stack>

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
