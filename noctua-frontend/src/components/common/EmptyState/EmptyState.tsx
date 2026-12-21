import { type ReactNode } from 'react';
import { OwlMark } from '../OwlMark/OwlMark';
import { Box } from './EmptyState.styles';

interface EmptyStateProps {
  title: string;
  description?: string;
  action?: ReactNode;
  // Moldura tracejada: para quando o vazio é a tela inteira, não um pedaço dela.
  framed?: boolean;
}

export function EmptyState({ title, description, action, framed = false }: EmptyStateProps) {
  return (
    <Box $framed={framed}>
      <OwlMark size={40} />
      <h3>{title}</h3>
      {description && <p>{description}</p>}
      {action}
    </Box>
  );
}
