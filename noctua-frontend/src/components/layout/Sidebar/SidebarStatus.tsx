import { useEffect, useState } from 'react';
import { RefreshCw } from 'lucide-react';
import { OwlEye } from '../../common';
import { useInstance } from '../../../contexts/InstanceContext';
import { formatRelative } from '../../../utils/formatters';
import { ClaudeIcon } from './ClaudeIcon';
import { GitProfile } from './GitProfile';
import {
  CompactBadge,
  CompactLink,
  CompactStack,
  Dot,
  FixLink,
  Group,
  Icons,
  Line,
  Popover,
  RefreshButton,
  Stack,
  UsageAnchor,
  UsageError,
  UsageHead,
  Updated,
  UsageTrigger,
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

// Rodapé da sidebar: Claude Code e fila, ícones do uso do plano (popover ao passar o mouse) e do perfil de git da máquina.
export function SidebarStatus({ compact = false }: { compact?: boolean }) {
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

  if (loading && !status)
    return compact ? (
      <CompactBadge title="Verificando…" role="img" aria-label="Verificando…">
        <Dot $tone="dim" />
      </CompactBadge>
    ) : (
      <Line>Verificando…</Line>
    );
  if (!status) {
    const message = error ?? 'Instância indisponível';
    return compact ? (
      <CompactBadge title={message} role="img" aria-label={message}>
        <Dot $tone="err" />
      </CompactBadge>
    ) : (
      <Line>{message}</Line>
    );
  }

  const claude = status.claudeCode;
  const claudeLabel = !claude.installed
    ? 'Claude Code não instalado'
    : claude.ready
      ? `Claude Code ${claude.version ?? ''}`.trim()
      : 'Claude Code sem acesso';

  const hasUsage = Boolean(usage?.fiveHour || usage?.sevenDay);

  const hasGit = Boolean(gitProfile && (gitProfile.name || gitProfile.email));

  const anchor = (
    <UsageAnchor $compact={compact}>
      <UsageTrigger
        type="button"
        aria-label="Uso do plano do Claude"
        aria-describedby="usage-popover"
      >
        <ClaudeIcon size={18} />
      </UsageTrigger>
      <Popover
        $compact={compact}
        $arrow={hasGit ? 'left' : 'right'}
        id="usage-popover"
        role="group"
        aria-label="Claude Code e uso do plano"
      >
        {claude.ready ? (
          <>
            <Line>
              <Dot $tone="ok" />
              {claudeLabel}
            </Line>
            <UsageHead>
              <span>
                <ClaudeIcon size={14} />
                Uso do plano
              </span>
              <RefreshButton
                type="button"
                aria-label="Atualizar o uso do plano"
                title="Atualizar o uso do plano (faz uma chamada mínima ao Claude e gasta uma fração ínfima do uso)"
                disabled={refreshingUsage}
                onClick={() => void refreshUsage()}
              >
                <RefreshCw
                  size={12}
                  aria-hidden="true"
                  className={refreshingUsage ? 'spin' : undefined}
                />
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
            {usage?.capturedAtUtc && (
              <Updated>Atualizado {formatRelative(usage.capturedAtUtc, now)}</Updated>
            )}
            {usageError && <UsageError role="alert">{usageError}</UsageError>}
          </>
        ) : (
          <UsageHead as="div">
            <span>{claude.message ?? 'Sem acesso ao Claude Code.'}</span>
          </UsageHead>
        )}
      </Popover>
    </UsageAnchor>
  );

  const statusGroup =
    queue || !claude.ready ? (
      <Group>
        {queue && (
          <Line>
            <OwlEye open={queue.running > 0} />
            {queueLabel(queue.running, queue.queued, queue.waiting)}
          </Line>
        )}
        {!claude.ready && (
          <Line title={claude.message ?? undefined}>
            <Dot $tone="err" />
            {claudeLabel}
            <FixLink to="/settings">Resolver</FixLink>
          </Line>
        )}
      </Group>
    ) : null;

  if (compact) {
    const queueText = queue ? queueLabel(queue.running, queue.queued, queue.waiting) : null;
    return (
      <CompactStack>
        {!claude.ready ? (
          <CompactLink
            to="/settings"
            title={`${claudeLabel}. Abrir configurações`}
            aria-label={`${claudeLabel}. Abrir configurações`}
          >
            <Dot $tone="err" />
          </CompactLink>
        ) : (
          queue &&
          queueText && (
            <CompactBadge title={queueText} role="img" aria-label={queueText}>
              <OwlEye open={queue.running > 0} />
            </CompactBadge>
          )
        )}
        {anchor}
        {hasGit && <GitProfile profile={gitProfile ?? null} compact />}
      </CompactStack>
    );
  }

  // Com git: o status em cima e, embaixo, o ícone do Claude ao lado do perfil.
  // Sem git: o status à esquerda e o ícone do Claude à direita.
  return hasGit ? (
    <Stack>
      {statusGroup}
      <Icons>
        {anchor}
        <GitProfile profile={gitProfile ?? null} />
      </Icons>
    </Stack>
  ) : (
    <Stack>
      <Icons>
        {statusGroup}
        {anchor}
      </Icons>
    </Stack>
  );
}
