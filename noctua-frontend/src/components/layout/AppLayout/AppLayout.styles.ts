import styled from 'styled-components';

export const Shell = styled.div`
  display: grid;
  grid-template-columns: auto 1fr;
  height: 100vh;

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
  padding: 24px;

  @media (max-width: 860px) {
    padding: 16px;
  }
`;
