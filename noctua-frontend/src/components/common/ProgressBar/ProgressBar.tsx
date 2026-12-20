import { Fill, Track } from './ProgressBar.styles';

interface ProgressBarProps {
  value: number;
  max: number;
  label: string;
  thin?: boolean;
}

// Barra de progresso: âmbar enquanto falta algo, verde quando tudo foi feito. Sem itens, fica vazia.
export function ProgressBar({ value, max, label, thin = false }: ProgressBarProps) {
  const percent = max > 0 ? Math.round((value / max) * 100) : 0;
  return (
    <Track
      $thin={thin}
      role="progressbar"
      aria-label={label}
      aria-valuemin={0}
      aria-valuemax={max}
      aria-valuenow={value}
    >
      <Fill $percent={percent} $complete={max > 0 && value >= max} />
    </Track>
  );
}
