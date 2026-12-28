import { type ReactNode } from 'react';
import { Scroll, Table as StyledTable } from './Table.styles';

export { ClickableRow } from './Table.styles';

interface TableProps {
  children: ReactNode;
  /** No telefone, cada linha vira um cartão (as células usam `data-label`). */
  stack?: boolean;
}

export function Table({ children, stack }: TableProps) {
  return (
    <Scroll>
      <StyledTable data-stack={stack || undefined}>{children}</StyledTable>
    </Scroll>
  );
}
