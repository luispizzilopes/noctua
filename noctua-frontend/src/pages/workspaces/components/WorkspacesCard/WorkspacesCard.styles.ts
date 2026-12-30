import styled from 'styled-components';
import { PHONE } from '../../../../styles/breakpoints';

// A busca (mín. 240px) e o botão não cabem lado a lado no telefone: quebram de linha e ocupam a largura toda.
export const HeaderActions = styled.div`
  display: flex;
  flex-wrap: wrap;
  align-items: center;
  gap: 10px;

  @media ${PHONE} {
    width: 100%;

    > * {
      flex: 1 1 100%;
    }
  }
`;
