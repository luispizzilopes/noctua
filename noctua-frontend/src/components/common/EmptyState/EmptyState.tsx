import { type ReactNode } from 'react';
import { Box } from './EmptyState.styles';

interface EmptyStateProps {
  title: string;
  description?: string;
  action?: ReactNode;
}

export function EmptyState({ title, description, action }: EmptyStateProps) {
  return (
    <Box>
      <h3>{title}</h3>
      {description && <p>{description}</p>}
      {action}
    </Box>
  );
}
