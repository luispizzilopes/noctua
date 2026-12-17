import { useEffect, useRef, useState } from 'react';
import { ArrowDownToLine } from 'lucide-react';
import { Button, FormError, Loading, Muted, Toggle } from '../../../../components/common';
import { useRunLiveLog } from '../../../../hooks/useRunLiveLog';
import { describeEntry } from '../../../../utils/runLog';
import { Bar, Line, Viewport } from './LiveLog.styles';

const TONES: Record<string, string> = {
  blocked: 'warn',
  error: 'err',
  'invalid-result': 'err',
  'artifact-missing': 'warn',
  'model-switched': 'warn',
  usage: 'dim',
  started: 'info',
  'step-finished': 'info',
  'tool-use': 'accent2',
  result: 'ok',
};

const NEAR_BOTTOM_PX = 40;

const timeOf = (iso: string) => new Date(iso).toLocaleTimeString('pt-BR', { hour12: false });

// Log em tempo real: a rolagem acompanha o fim e pausa quando o usuário sobe (RN-E01).
export function LiveLog({ runId, live }: { runId: string; live: boolean }) {
  const { entries, loading, error, hasEarlier, trimmed, loadEarlier } = useRunLiveLog(runId);
  const viewport = useRef<HTMLDivElement>(null);
  const [follow, setFollow] = useState(true);
  const [technical, setTechnical] = useState(false);

  const visible = technical ? entries : entries.filter((entry) => entry.type !== 'raw');

  useEffect(() => {
    const node = viewport.current;
    if (node && follow) node.scrollTop = node.scrollHeight;
  }, [visible.length, follow]);

  function handleScroll() {
    const node = viewport.current;
    if (!node) return;
    setFollow(node.scrollHeight - node.scrollTop - node.clientHeight <= NEAR_BOTTOM_PX);
  }

  return (
    <div>
      <Bar>
        {hasEarlier && (
          <Button size="sm" onClick={loadEarlier}>
            Carregar anteriores
          </Button>
        )}
        {trimmed && <Muted>Mostrando só as linhas mais recentes.</Muted>}
        {live && <Muted>Ao vivo</Muted>}
        <Toggle label="Eventos técnicos" checked={technical} onChange={setTechnical} />
        <Muted>Eventos técnicos</Muted>
        {!follow && (
          <Button size="sm" onClick={() => setFollow(true)}>
            <ArrowDownToLine size={13} /> Voltar ao fim
          </Button>
        )}
      </Bar>
      {loading && entries.length === 0 && <Loading />}
      <FormError message={error} />
      <Viewport ref={viewport} onScroll={handleScroll} aria-label="Log da execução">
        {!loading && visible.length === 0 && <Muted>Nenhuma linha no log.</Muted>}
        {visible.map((entry, index) => (
          <Line key={`${entry.timestamp}-${index}`} $tone={TONES[entry.type] ?? 'text'}>
            <time dateTime={entry.timestamp}>{timeOf(entry.timestamp)}</time>
            <span>{entry.type}</span>
            <span>{describeEntry(entry)}</span>
          </Line>
        ))}
      </Viewport>
    </div>
  );
}
