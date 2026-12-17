import styled from 'styled-components';

export const List = styled.div`
  display: flex;
  gap: 24px;
  border-bottom: 1px solid var(--line);
  overflow-x: auto;
`;

export const Tab = styled.button<{ $active: boolean }>`
  position: relative;
  background: none;
  border: 0;
  color: ${({ $active }) => ($active ? 'var(--text)' : 'var(--muted)')};
  padding: 10px 0;
  white-space: nowrap;
  transition: color var(--fast) var(--ease);

  &::after {
    content: '';
    position: absolute;
    left: 0;
    right: 0;
    bottom: -1px;
    height: 2px;
    background: ${({ $active }) => ($active ? 'var(--accent)' : 'transparent')};
    border-radius: 2px;
  }

  &:hover {
    color: var(--text);
  }
`;
