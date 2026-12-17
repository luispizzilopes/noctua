import { StyledChip, Dot, type Tone } from '../Chip/Chip.styles';

interface StatusChipProps {
  tone: Tone;
  label: string;
}

export function StatusChip({ tone, label }: StatusChipProps) {
  return (
    <StyledChip $tone={tone}>
      <Dot aria-hidden="true" />
      {label}
    </StyledChip>
  );
}
