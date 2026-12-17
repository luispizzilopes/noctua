import type { UsageWindow } from '../../../services/instance/instanceService';
import { formatReset } from '../../../utils/formatters';
import { Fill, Head, Hint, Meter, Track } from './UsageMeter.styles';

interface UsageMeterProps {
  label: string;
  window: UsageWindow | null;
  now: Date;
}

const level = (utilization: number) =>
  utilization >= 0.95 ? 'err' : utilization >= 0.8 ? 'warn' : 'ok';

// Uma janela do plano (sessão de 5 h ou semana): percentual usado e quando reinicia.
export function UsageMeter({ label, window, now }: UsageMeterProps) {
  const percent = window ? Math.round(window.utilization * 100) : null;
  // Se já reiniciou desde a leitura, o uso voltou a zero (o valor real aparece na próxima chamada ao Claude).
  const reset = window ? new Date(window.resetsAtUtc) : null;
  const expired = Boolean(
    window && (window.expired || (reset && reset.getTime() <= now.getTime())),
  );
  const shown = expired ? 0 : (percent ?? 0);

  return (
    <Meter>
      <Head>
        <span>{label}</span>
        <strong>{window ? `${shown}%` : '—'}</strong>
      </Head>
      <Track
        role="progressbar"
        aria-label={label}
        aria-valuemin={0}
        aria-valuemax={100}
        aria-valuenow={window ? shown : undefined}
      >
        <Fill
          $level={level(expired ? 0 : (window?.utilization ?? 0))}
          style={{ width: `${shown}%` }}
        />
      </Track>
      {window && <Hint>{expired ? 'Nova janela' : `Reinicia ${formatReset(reset, now)}`}</Hint>}
    </Meter>
  );
}
