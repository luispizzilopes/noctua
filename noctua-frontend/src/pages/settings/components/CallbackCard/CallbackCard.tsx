import { useEffect, useState } from 'react';
import { Copy } from 'lucide-react';
import {
  Button,
  Card,
  FormError,
  Input,
  Loading,
  Muted,
  Row,
  Stack,
  useToast,
} from '../../../../components/common';
import { useCallbackSettings } from '../../../../hooks/useSettings';
import { CALLBACK_PATH } from '../../../../types/automation';

// URL pública base e limites do callback das etapas HTTP (RN-H36, RN-H37). O Noctua não embute nem gerencia túnel: quem quiser
// receber de serviços externos monta o seu (ngrok, cloudflared...) e informa o endereço dele aqui. O Host público só vale na
// rota de callback; todo o resto continua só local.
export function CallbackCard() {
  const { settings, loading, error, replace, saving, saveError, resetError } =
    useCallbackSettings();
  const toast = useToast();
  const [url, setUrl] = useState('');

  useEffect(() => {
    if (settings) setUrl(settings.publicBaseUrl ?? '');
  }, [settings]);

  const base = (url.trim() || settings?.localBaseUrl || 'http://127.0.0.1:15000').replace(
    /\/+$/,
    '',
  );
  const example = `${base}${CALLBACK_PATH}<token>`;

  async function save() {
    if (!settings) return;
    const saved = await replace({
      publicBaseUrl: url.trim() || null,
      maxBodyBytes: settings.maxBodyBytes,
      maxPerTokenPerMinute: settings.maxPerTokenPerMinute,
      maxPerOriginPerMinute: settings.maxPerOriginPerMinute,
      defaultDeadlineMinutes: settings.defaultDeadlineMinutes,
      maxDeadlineMinutes: settings.maxDeadlineMinutes,
    });
    if (saved) {
      setUrl(saved.publicBaseUrl ?? '');
      toast.show(
        saved.publicBaseUrl
          ? 'URL pública salva. As próximas execuções usam este endereço.'
          : 'URL pública removida: o callback volta ao endereço local.',
        'success',
      );
    }
  }

  async function copy() {
    try {
      await navigator.clipboard.writeText(example);
      toast.show('Endereço de exemplo copiado.', 'success');
    } catch {
      toast.show('Não foi possível copiar. Selecione o texto e copie manualmente.', 'error');
    }
  }

  return (
    <Card title="Callback das etapas HTTP">
      <Stack $gap={12}>
        <Muted>
          Uma etapa HTTP com callback espera o serviço chamar de volta um endereço de uso único.
          Para serviços externos alcançarem esta máquina, monte um túnel seu (como ngrok ou
          cloudflared) e informe aqui o endereço público dele. O Noctua não cria nem gerencia túnel,
          e só a rota de callback responde nesse endereço.
        </Muted>
        {loading && <Loading />}
        {settings && (
          <>
            <Input
              label="URL pública base"
              value={url}
              placeholder="https://abc.ngrok.app"
              onChange={(event) => {
                setUrl(event.target.value);
                resetError();
              }}
              hint="Só esquema, host e porta, sem caminho. Precisa ser https (http só para o próprio computador)."
            />
            <Row $wrap $gap={8}>
              <span>Exemplo de endereço:</span>
              <code aria-label="Exemplo de endereço do callback">{example}</code>
              <Button size="sm" aria-label="Copiar exemplo de endereço" onClick={() => void copy()}>
                <Copy size={13} /> Copiar
              </Button>
            </Row>
            {!settings.publicBaseUrl && (
              <Muted>
                Sem URL pública, o endereço é o local e serviços externos não o alcançam. Para
                esses, prefira a etapa HTTP com polling.
              </Muted>
            )}
            <div>
              <Button
                loading={saving}
                disabled={url.trim() === (settings.publicBaseUrl ?? '')}
                onClick={() => void save()}
              >
                Salvar
              </Button>
            </div>
          </>
        )}
        <FormError message={saveError ?? error} />
      </Stack>
    </Card>
  );
}
