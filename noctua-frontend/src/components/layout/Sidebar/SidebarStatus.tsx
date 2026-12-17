import { useEffect, useState } from 'react';
import { RefreshCw } from 'lucide-react';
import { OwlEye } from '../../common';
import { useInstance } from '../../../contexts/InstanceContext';
import { formatRelative } from '../../../utils/formatters';
import { GitProfile } from './GitProfile';
import {
  Dot,
  FixLink,
  Group,
  Line,
  RefreshButton,
  Stack,
  UsageError,
  UsageHead,
} from './SidebarStatus.styles';
import { UsageMeter } from './UsageMeter';

function queueLabel(running: number, queued: number, waiting: number): string {
  if (running === 0 && queued === 0 && waiting === 0) return 'Em vigília';
  const parts = [];
  if (running > 0) parts.push(`${running} rodando`);
  if (queued > 0) parts.push(`${queued} na fila`);
  if (waiting > 0) parts.push(`${waiting} aguardando`);
  return `Fila: ${parts.join(', ')}`;
}

// Atualiza a cada minuto para os "reinicia em…" e o fim de uma janela não ficarem parados.
function useNow(intervalMs = 60_000) {
  const [now, setNow] = useState(() => new Date());
  useEffect(() => {
    const id = window.setInterval(() => setNow(new Date()), intervalMs);
    return () => window.clearInterval(id);
  }, [intervalMs]);
  return now;
}

// Rodapé da sidebar: Claude Code e fila, uso do plano (sessão e semana) e o perfil de git da máquina.
export function SidebarStatus() {
  const {
    status,
    queue,
    loading,
    error,
    usage,
    gitProfile,
    refreshingUsage,
    usageError,
    refreshUsage,
  } = useInstance();
  const now = useNow();

  if (loading && !status) return <Line>Verificando…</Line>;
  if (!status) return <Line>{error ?? 'Instância indisponível'}</Line>;

  const claude = status.claudeCode;
  const claudeLabel = !claude.installed
    ? 'Claude Code não instalado'
    : claude.ready
      ? `Claude Code ${claude.version ?? ''}`.trim()
      : 'Claude Code sem acesso';

  const hasUsage = Boolean(usage?.fiveHour || usage?.sevenDay);

  return (
    <Stack>
      <Group>
        <Line title={claude.message ?? undefined}>
          <Dot $tone={claude.ready ? 'ok' : 'err'} />
          {claudeLabel}
          {!claude.ready && <FixLink to="/settings">Resolver</FixLink>}
        </Line>
        {queue && (
          <Line>
            <OwlEye open={queue.running > 0} />
            {queueLabel(queue.running, queue.queued, queue.waiting)}
          </Line>
        )}
      </Group>

      {claude.ready && (
        <Group>
          <UsageHead>
            <span>
              {usage?.capturedAtUtc
                ? `Uso do plano · ${formatRelative(usage.capturedAtUtc, now)}`
                : 'Uso do plano'}
            </span>
            <RefreshButton
              type="button"
              aria-label="Atualizar o uso do plano"
              title="Atualizar o uso do plano (faz uma chamada mínima ao Claude e gasta uma fração ínfima do uso)"
              disabled={refreshingUsage}
              onClick={() => void refreshUsage()}
            >
              <RefreshCw size={12} aria-hidden="true" />
            </RefreshButton>
          </UsageHead>
          {hasUsage ? (
            <>
              <UsageMeter label="Sessão (5 h)" window={usage?.fiveHour ?? null} now={now} />
              <UsageMeter label="Semana" window={usage?.sevenDay ?? null} now={now} />
            </>
          ) : (
            <UsageHead as="div">
              <span>
                {refreshingUsage
                  ? 'Lendo o uso do plano…'
                  : 'Ainda sem leitura. Clique em atualizar.'}
              </span>
            </UsageHead>
          )}
          {usageError && <UsageError role="alert">{usageError}</UsageError>}
        </Group>
      )}

      <GitProfile profile={gitProfile ?? null} />
    </Stack>
  );
}
