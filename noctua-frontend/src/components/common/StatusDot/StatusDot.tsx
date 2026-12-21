import { type ReactNode } from 'react';
import { Dot, Wrap } from './StatusDot.styles';

export type DotTone = 'ok' | 'err' | 'warn' | 'accent' | 'muted';

interface StatusDotProps {
  tone?: DotTone;
  children: ReactNode;
}

// Ponto de estado com rótulo: só estados que significam algo ganham cor.
export function StatusDot({ tone = 'muted', children }: StatusDotProps) {
  return (
    <Wrap>
      <Dot $tone={tone} aria-hidden />
      {children}
    </Wrap>
  );
}
