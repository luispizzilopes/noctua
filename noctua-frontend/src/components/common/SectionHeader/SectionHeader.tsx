import { type ReactNode } from 'react';
import { Bar } from './SectionHeader.styles';

interface SectionHeaderProps {
  title: string;
  description?: string;
  actions?: ReactNode;
}

// Cabeçalho de uma seção dentro da página: título, uma linha de explicação e a ação principal.
export function SectionHeader({ title, description, actions }: SectionHeaderProps) {
  return (
    <Bar>
      <div>
        <h3>{title}</h3>
        {description && <p>{description}</p>}
      </div>
      {actions}
    </Bar>
  );
}
