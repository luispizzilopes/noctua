import type { Tone } from '../Chip/Chip.styles';
import { Status } from './StatusChip.styles';

interface StatusChipProps {
  tone: Tone;
  label: string;
}

// Estado: ponto e rótulo em texto. A cor só aparece onde significa algo (ok, erro, atenção).
export function StatusChip({ tone, label }: StatusChipProps) {
  const color =
    tone === 'ok' || tone === 'err' || tone === 'warn' ? tone : tone === 'info' ? 'accent' : 'dim';
  return <Status $color={color}>{label}</Status>;
}
