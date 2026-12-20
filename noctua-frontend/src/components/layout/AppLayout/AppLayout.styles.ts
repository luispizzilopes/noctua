import styled, { keyframes } from 'styled-components';

const enter = keyframes`
  from { opacity: 0; transform: translateY(8px); }
  to { opacity: 1; transform: translateY(0); }
`;

export const Shell = styled.div`
  display: grid;
  grid-template-columns: auto minmax(0, 1fr);
  height: 100vh;
  height: 100dvh;

  @media (max-width: 860px) {
    grid-template-columns: 1fr;
  }
`;

export const Main = styled.div`
  display: flex;
  flex-direction: column;
  min-width: 0;
  overflow: hidden;
`;

export const Content = styled.main`
  flex: 1;
  overflow: auto;
  padding: 32px;

  > * {
    animation: ${enter} var(--enter) var(--ease);
  }

  @media (max-width: 860px) {
    padding: 20px 16px;
  }
`;

// A largura máxima e a entrada valem para a página inteira como um bloco só. Aplicar isto a cada filho direto
// também atingia os fundos de modal (position: fixed), que ficavam presos a 1440px e sem a animação própria.
export const Page = styled.div`
  animation: ${enter} var(--enter) var(--ease);
`;
