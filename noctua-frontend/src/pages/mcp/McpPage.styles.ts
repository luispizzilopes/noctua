import styled from 'styled-components';

// Spinner com a mensagem logo abaixo, os dois centralizados.
export const LoadingBox = styled.div`
  display: flex;
  flex-direction: column;
  align-items: center;
  gap: 4px;
  padding: 24px 0;
  text-align: center;

  > div:first-child {
    min-height: 0;
  }
`;
