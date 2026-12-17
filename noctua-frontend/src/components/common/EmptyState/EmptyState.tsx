import { type ReactNode } from 'react';
import { OwlMark } from '../OwlMark/OwlMark';
import { Box } from './EmptyState.styles';

interface EmptyStateProps {
  title: string;
  description?: string;
  action?: ReactNode;
}

export function EmptyState({ title, description, action }: EmptyStateProps) {
  return (
    <Box>
      <OwlMark size={40} />
      <h3>{title}</h3>
      {description && <p>{description}</p>}
      {action}
    </Box>
  );
}
