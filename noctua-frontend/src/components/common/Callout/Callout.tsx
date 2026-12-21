import { type ReactNode } from 'react';
import type { LucideIcon } from 'lucide-react';
import { Box } from './Callout.styles';

interface CalloutProps {
  icon: LucideIcon;
  title?: string;
  children: ReactNode;
}

// Aviso fixo da tela (ex.: como o cofre protege os valores): mais visível que um texto cinza.
export function Callout({ icon: Icon, title, children }: CalloutProps) {
  return (
    <Box>
      <Icon size={18} aria-hidden />
      <div>
        {title && <strong>{title}</strong>}
        <p>{children}</p>
      </div>
    </Box>
  );
}
