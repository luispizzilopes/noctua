import styled from 'styled-components';

export const Stack = styled.div`
  position: fixed;
  right: 16px;
  bottom: 16px;
  z-index: 200;
  display: flex;
  flex-direction: column;
  gap: 8px;
  max-width: calc(100vw - 32px);
`;

export const Item = styled.div<{ $kind: 'success' | 'error' | 'info' }>`
  background: var(--panel);
  border: 1px solid var(--line);
  border-left: 3px solid
    ${({ $kind }) => ($kind === 'success' ? 'var(--ok)' : $kind === 'error' ? 'var(--err)' : 'var(--info)')};
  border-radius: var(--radius-sm);
  box-shadow: var(--shadow);
  padding: 10px 14px;
  font-size: 13px;
  width: 340px;
  max-width: 100%;
`;
