import { useState, type KeyboardEvent } from 'react';
import { Plus, Trash2 } from 'lucide-react';
import {
  Button,
  Card,
  EmptyState,
  FormError,
  Input,
  Loading,
  Muted,
  Stack,
  useToast,
} from '../../../../components/common';
import { useHttpHosts } from '../../../../hooks/useSettings';
import { AddRow, Hint, HostRow } from './HttpHostsCard.styles';

// Destinos de rede interna que as etapas HTTP podem alcançar (RN-H10, RN-H11). Fora desta lista, loopback, redes privadas e
// metadados de nuvem são recusados; liberar "localhost:3000" libera só essa combinação.
export function HttpHostsCard() {
  const { hosts, loading, error, replace, saving, saveError, resetError } = useHttpHosts();
  const toast = useToast();
  const [text, setText] = useState('');

  async function add() {
    const entry = text.trim();
    if (!entry) return;
    const saved = await replace([...hosts, entry]);
    if (saved) {
      setText('');
      toast.show(`"${entry}" foi liberado para as etapas HTTP.`, 'success');
    }
  }

  async function remove(host: string) {
    const saved = await replace(hosts.filter((item) => item !== host));
    if (saved) toast.show(`"${host}" deixou de ser permitido.`, 'success');
  }

  function handleKey(event: KeyboardEvent<HTMLInputElement>) {
    if (event.key === 'Enter') {
      event.preventDefault();
      void add();
    }
  }

  return (
    <Card title="Destinos das etapas HTTP">
      <Stack $gap={12}>
        <Muted>
          Por segurança, as etapas HTTP não alcançam a rede interna (localhost, redes privadas,
          metadados de nuvem). Libere aqui só o que você precisa, como <code>localhost:3000</code>.
          Uma automação importada nunca altera esta lista.
        </Muted>
        <AddRow>
          <Input
            label="Host permitido"
            value={text}
            placeholder="localhost:3000"
            onChange={(event) => {
              setText(event.target.value);
              resetError();
            }}
            onKeyDown={handleKey}
          />
          <Button
            aria-label="Adicionar host"
            disabled={!text.trim()}
            loading={saving}
            onClick={() => void add()}
          >
            <Plus size={14} /> Adicionar
          </Button>
        </AddRow>
        <Hint>Só o host e, se quiser, a porta. Sem http://, caminho nem curinga.</Hint>
        <FormError message={saveError ?? error} />
        {loading && <Loading />}
        {!loading && !error && hosts.length === 0 && (
          <EmptyState
            title="Nenhum host liberado"
            description="Só destinos públicos são alcançados pelas etapas HTTP."
          />
        )}
        {hosts.map((host) => (
          <HostRow key={host}>
            <code>{host}</code>
            <Button
              size="sm"
              variant="danger"
              aria-label={`Remover ${host}`}
              disabled={saving}
              onClick={() => void remove(host)}
            >
              <Trash2 size={13} />
            </Button>
          </HostRow>
        ))}
      </Stack>
    </Card>
  );
}
