import styled from 'styled-components';

export const List = styled.div`
  display: flex;
  gap: 4px;
  border-bottom: 1px solid var(--line);
  overflow-x: auto;
`;

export const Tab = styled.button<{ $active: boolean }>`
  background: none;
  border: 0;
  border-bottom: 2px solid ${({ $active }) => ($active ? 'var(--accent)' : 'transparent')};
  color: ${({ $active }) => ($active ? 'var(--accent2)' : 'var(--muted)')};
  padding: 8px 14px;
  white-space: nowrap;

  &:hover {
    color: var(--text);
  }
`;
