import { type ReactNode } from 'react';
import { StyledChip, type Tone } from './Chip.styles';

export type { Tone };

interface ChipProps {
  tone?: Tone;
  children: ReactNode;
}

export function Chip({ tone = 'muted', children }: ChipProps) {
  return <StyledChip $tone={tone}>{children}</StyledChip>;
}
