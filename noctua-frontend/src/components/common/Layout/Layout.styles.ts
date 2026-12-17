import styled from 'styled-components';

export const Stack = styled.div<{ $gap?: number }>`
  display: flex;
  flex-direction: column;
  gap: ${({ $gap = 16 }) => $gap}px;
`;

export const Row = styled.div<{ $gap?: number; $wrap?: boolean }>`
  display: flex;
  align-items: center;
  gap: ${({ $gap = 10 }) => $gap}px;
  flex-wrap: ${({ $wrap }) => ($wrap ? 'wrap' : 'nowrap')};
`;

// Grade de campos. Cada campo ocupa 3 linhas compartilhadas (rótulo, controle, dica) via subgrid, então os controles
// ficam alinhados mesmo quando um rótulo quebra em duas linhas ou só alguns campos têm dica.
export const FormGrid = styled.div<{ $min?: number }>`
  display: grid;
  grid-template-columns: repeat(auto-fit, minmax(min(100%, ${({ $min = 200 }) => $min}px), 1fr));
  column-gap: 12px;
  row-gap: 0;
  align-items: start;

  > label,
  > div {
    min-width: 0;
    padding-bottom: 12px;
  }

  @supports (grid-template-rows: subgrid) {
    > label,
    > div {
      display: grid;
      grid-row: span 3;
      grid-template-rows: subgrid;
      row-gap: 6px;
    }
  }
`;

export const Muted = styled.span`
  color: var(--muted);
  font-size: 12.5px;
`;

export const Spacer = styled.span`
  flex: 1;
`;

export const ListItem = styled.div`
  display: flex;
  align-items: center;
  gap: 12px;
  padding: 10px 0;
  border-bottom: 1px solid var(--line);

  &:last-child {
    border-bottom: 0;
  }
`;

export const Code = styled.code`
  font-family: var(--font-mono);
  font-size: 12.5px;
  word-break: break-all;
`;
