import { type ReactNode } from 'react';
import { Scroll, Table as StyledTable } from './Table.styles';

export { ClickableRow } from './Table.styles';

export function Table({ children }: { children: ReactNode }) {
  return (
    <Scroll>
      <StyledTable>{children}</StyledTable>
    </Scroll>
  );
}
