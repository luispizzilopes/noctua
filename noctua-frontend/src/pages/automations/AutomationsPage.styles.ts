import styled from 'styled-components';
import { PHONE } from '../../styles/breakpoints';

export const Filters = styled.div`
  display: flex;
  gap: 12px;
  flex-wrap: wrap;
  margin-bottom: 12px;

  > * {
    min-width: 200px;
  }

  @media ${PHONE} {
    > * {
      flex: 1 1 100%;
    }
  }
`;

// Árvore de pastas ao lado da lista; em telas estreitas a árvore vai para cima.
export const Split = styled.div`
  display: grid;
  grid-template-columns: 240px minmax(0, 1fr);
  gap: 16px;
  align-items: start;

  @media (max-width: 900px) {
    grid-template-columns: minmax(0, 1fr);
  }
`;

export const Main = styled.div`
  min-width: 0;
`;
