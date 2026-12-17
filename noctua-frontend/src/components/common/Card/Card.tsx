import { type ReactNode } from 'react';
import { Box, Heading, Spacer } from './Card.styles';

interface CardProps {
  title?: string;
  actions?: ReactNode;
  children: ReactNode;
}

export function Card({ title, actions, children }: CardProps) {
  return (
    <Box>
      {title && (
        <Heading>
          {title}
          <Spacer />
          {actions}
        </Heading>
      )}
      {children}
    </Box>
  );
}
