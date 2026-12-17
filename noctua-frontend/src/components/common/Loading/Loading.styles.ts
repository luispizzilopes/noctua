import styled, { keyframes } from 'styled-components';

const spin = keyframes`
  to { transform: rotate(360deg); }
`;

export const Wrapper = styled.div<{ $fill: boolean }>`
  display: grid;
  place-items: center;
  min-height: ${({ $fill }) => ($fill ? '100vh' : '120px')};
`;

export const Ring = styled.div`
  width: 28px;
  height: 28px;
  border: 3px solid var(--line);
  border-top-color: var(--accent);
  border-radius: 50%;
  animation: ${spin} 0.8s linear infinite;
`;
