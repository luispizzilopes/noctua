import { OwlEye } from '../../common';
import { useInstance } from '../../../contexts/InstanceContext';
import { Dot, FixLink, Line } from './SidebarStatus.styles';

function queueLabel(running: number, queued: number, waiting: number): string {
  if (running === 0 && queued === 0 && waiting === 0) return 'Em vigília';
  const parts = [];
  if (running > 0) parts.push(`${running} rodando`);
  if (queued > 0) parts.push(`${queued} na fila`);
  if (waiting > 0) parts.push(`${waiting} aguardando`);
  return `Fila: ${parts.join(', ')}`;
}

// Rodapé da sidebar: estado do Claude Code e da fila de execuções.
export function SidebarStatus() {
  const { status, queue, loading, error } = useInstance();

  if (loading && !status) return <Line>Verificando…</Line>;
  if (!status) return <Line>{error ?? 'Instância indisponível'}</Line>;

  const claude = status.claudeCode;
  const claudeLabel = !claude.installed
    ? 'Claude Code não instalado'
    : claude.ready
      ? `Claude Code ${claude.version ?? ''}`.trim()
      : 'Claude Code sem acesso';

  return (
    <>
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
    </>
  );
}
