import styled from 'styled-components';

export const Track = styled.div<{ $thin: boolean }>`
  width: 100%;
  height: ${({ $thin }) => ($thin ? '3px' : '6px')};
  overflow: hidden;
  background: var(--line);
  border-radius: 999px;
`;

export const Fill = styled.div<{ $percent: number; $complete: boolean }>`
  width: ${({ $percent }) => $percent}%;
  height: 100%;
  background: ${({ $complete }) => ($complete ? 'var(--ok)' : 'var(--accent)')};
  border-radius: inherit;
  transition:
    width var(--enter) var(--ease),
    background-color var(--fast) var(--ease);
`;
