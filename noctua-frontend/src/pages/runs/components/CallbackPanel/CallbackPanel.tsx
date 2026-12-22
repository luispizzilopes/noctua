import { useEffect, useState } from 'react';
import { Clock, Send, ShieldAlert } from 'lucide-react';
import {
  Button,
  Chip,
  FormError,
  Modal,
  Muted,
  Stack,
  Textarea,
  type Tone,
} from '../../../../components/common';
import type { CallbackStatus, CallbackWaitResponse, RunResponse } from '../../../../types/run';
import { formatDateTime } from '../../../../utils/formatters';
import { formatCountdown } from '../PollPanel/PollPanel';
import { Facts, Head, Panel } from '../PollPanel/PollPanel.styles';

interface CallbackPanelProps {
  run: RunResponse;
  stepNames: Record<string, string>;
  /** Prorroga o prazo da espera pendente (RN-H32). */
  onExtend: (minutes: number) => void;
  /** Envia um callback manual: consome o token de verdade (RN-H40). */
  onSimulate: (stepRunId: string, body: string) => void;
  extending?: boolean;
  simulating?: boolean;
  error?: string | null;
}

const EXTENSIONS = [
  { label: '+1 h', minutes: 60 },
  { label: '+24 h', minutes: 24 * 60 },
];

const STATUS: Record<CallbackStatus, { label: string; tone: Tone }> = {
  Pending: { label: 'aguardando a chamada', tone: 'info' },
  Consumed: { label: 'chamada recebida', tone: 'ok' },
  Expired: { label: 'prazo esgotado', tone: 'warn' },
  Cancelled: { label: 'cancelada', tone: 'muted' },
};

function useSecondTick(active: boolean) {
  const [now, setNow] = useState(() => Date.now());
  useEffect(() => {
    if (!active) return undefined;
    const id = window.setInterval(() => setNow(Date.now()), 1000);
    return () => window.clearInterval(id);
  }, [active]);
  return now;
}

// A espera do callback de uma etapa HTTP: motivo "chamada", prazo restante com contagem regressiva, prorrogação e o callback
// manual para depurar (RN-H32, RN-H40). O token nunca chega à tela: só o caminho mascarado (RN-H44). A execução fica Aguardando,
// sem ocupar vaga, e a tela atualiza quando o callback chega (evento em tempo real).
export function CallbackPanel({
  run,
  stepNames,
  onExtend,
  onSimulate,
  extending = false,
  simulating = false,
  error,
}: CallbackPanelProps) {
  const waits = (run.callbackWaits ?? []).filter(
    (wait) => wait.accepted || wait.status !== 'Cancelled',
  );
  const waiting = run.state === 'Waiting' && run.waitReason === 'Callback';
  const now = useSecondTick(waiting);
  const [manual, setManual] = useState<CallbackWaitResponse | null>(null);

  if (waits.length === 0) return null;

  return (
    <>
      {waits.map((wait) => (
        <WaitCard
          key={wait.id}
          wait={wait}
          name={`${stepNames[wait.stepKey] ?? wait.stepKey}${wait.itemIndex !== null ? ` · item ${wait.itemIndex + 1}` : ''}`}
          active={waiting && wait.status === 'Pending' && wait.accepted}
          now={now}
          extending={extending}
          error={error}
          onExtend={onExtend}
          onManual={() => setManual(wait)}
        />
      ))}
      {manual && (
        <ManualDialog
          wait={manual}
          sending={simulating}
          error={error}
          onCancel={() => setManual(null)}
          onSend={(body) => {
            onSimulate(manual.stepRunId, body);
            setManual(null);
          }}
        />
      )}
    </>
  );
}

interface WaitCardProps {
  wait: CallbackWaitResponse;
  name: string;
  active: boolean;
  now: number;
  extending: boolean;
  error?: string | null;
  onExtend: (minutes: number) => void;
  onManual: () => void;
}

function WaitCard({
  wait,
  name,
  active,
  now,
  extending,
  error,
  onExtend,
  onManual,
}: WaitCardProps) {
  const expires = new Date(wait.expiresAtUtc).getTime();
  const limitReached = wait.extensions >= wait.maxExtensions;
  const status = STATUS[wait.status];

  return (
    <Panel aria-label={`Callback de ${name}`}>
      <Head>
        <strong>{name}</strong>
        {active ? (
          <Chip tone="info">Aguardando · chamada</Chip>
        ) : (
          <Chip tone={status.tone}>{status.label}</Chip>
        )}
        {wait.receivedManually && (
          <Chip tone="violet">enviado manualmente por {wait.receivedBy}</Chip>
        )}
        {active && (
          <Button size="sm" onClick={onManual} aria-label={`Enviar callback manual de ${name}`}>
            <Send size={13} /> Enviar callback manual
          </Button>
        )}
      </Head>

      {active && (
        <>
          <Facts>
            <div>
              <dt>Prazo restante</dt>
              <dd>{formatCountdown(expires - now)}</dd>
            </div>
            <div>
              <dt>Vence em</dt>
              <dd>{formatDateTime(wait.expiresAtUtc)}</dd>
            </div>
            <div>
              <dt>Prorrogações</dt>
              <dd>
                {wait.extensions} de {wait.maxExtensions}
              </dd>
            </div>
            <div>
              <dt>Endereço</dt>
              <dd>
                <code aria-label="Endereço do callback">{wait.maskedPath}</code>
              </dd>
            </div>
          </Facts>
          <Stack $gap={8}>
            <span>
              <Clock size={13} aria-hidden /> Prorrogar o prazo:
            </span>
            <div>
              {EXTENSIONS.map((extension) => (
                <Button
                  key={extension.minutes}
                  size="sm"
                  aria-label={`Prorrogar ${extension.label}`}
                  disabled={extending || limitReached}
                  onClick={() => onExtend(extension.minutes)}
                >
                  {extension.label}
                </Button>
              ))}
            </div>
            {limitReached && <Muted>O limite de prorrogações desta etapa foi atingido.</Muted>}
          </Stack>
        </>
      )}

      {!active && wait.consumedAtUtc && (
        <Muted>Chegou em {formatDateTime(wait.consumedAtUtc)}.</Muted>
      )}
      {!active && wait.status === 'Expired' && (
        <Muted>O prazo venceu em {formatDateTime(wait.expiresAtUtc)} sem chamada.</Muted>
      )}
      {error && <FormError message={error} />}
    </Panel>
  );
}

interface ManualDialogProps {
  wait: CallbackWaitResponse;
  sending: boolean;
  error?: string | null;
  onCancel: () => void;
  onSend: (body: string) => void;
}

// O callback manual consome o token de verdade: depois dele o serviço não consegue mais chamar esta espera (RN-H40).
function ManualDialog({ wait, sending, error, onCancel, onSend }: ManualDialogProps) {
  const [body, setBody] = useState('{\n  "status": "ok"\n}');

  return (
    <Modal
      title="Enviar callback manual"
      onClose={onCancel}
      actions={
        <>
          <Button onClick={onCancel}>Cancelar</Button>
          <Button variant="primary" loading={sending} onClick={() => onSend(body)}>
            <Send size={13} /> Enviar callback
          </Button>
        </>
      }
    >
      <Stack $gap={12}>
        <Muted>
          <ShieldAlert size={14} aria-hidden /> Isto consome o token de verdade: depois do callback
          manual, o serviço não consegue mais chamar a espera de <code>{wait.stepKey}</code>. A
          validação do remetente é dispensada e o envio fica registrado com o seu usuário.
        </Muted>
        <Textarea
          label="Corpo do callback"
          rows={8}
          value={body}
          onChange={(event) => setBody(event.target.value)}
        />
        {error && <FormError message={error} />}
      </Stack>
    </Modal>
  );
}
