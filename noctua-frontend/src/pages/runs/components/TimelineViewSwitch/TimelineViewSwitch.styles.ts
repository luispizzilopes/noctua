import styled from 'styled-components';

export const Group = styled.div`
  display: inline-flex;
  padding: 3px;
  background: var(--bg2);
  border: 1px solid var(--line);
  border-radius: 10px;
`;

export const Option = styled.button<{ $active: boolean }>`
  height: 28px;
  padding: 0 12px;
  font-size: 13px;
  color: ${({ $active }) => ($active ? 'var(--text)' : 'var(--muted)')};
  background: ${({ $active }) => ($active ? 'var(--panel2)' : 'transparent')};
  border: 0;
  border-radius: 7px;
  box-shadow: ${({ $active }) => ($active ? 'var(--highlight)' : 'none')};
  transition:
    background-color var(--fast) var(--ease),
    color var(--fast) var(--ease);

  &:hover {
    color: var(--text);
  }
`;
