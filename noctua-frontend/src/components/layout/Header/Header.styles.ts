import styled from 'styled-components';

export const Bar = styled.header`
  display: flex;
  align-items: center;
  gap: 12px;
  height: 64px;
  padding: 0 32px;
  border-bottom: 1px solid var(--line);
  background: var(--bg);

  h1 {
    margin: 0;
    font-size: 16px;
    line-height: 24px;
    font-weight: 500;
  }

  @media (max-width: 860px) {
    padding: 0 16px;
  }
`;

export const Spacer = styled.div`
  flex: 1;
`;

export const IconButton = styled.button`
  display: grid;
  place-items: center;
  width: 36px;
  height: 36px;
  color: var(--muted);
  background: transparent;
  border: 1px solid var(--line);
  border-radius: 8px;
  transition:
    background-color var(--fast) var(--ease),
    color var(--fast) var(--ease),
    border-color var(--fast) var(--ease);

  &:hover {
    background: var(--panel2);
    color: var(--text);
    border-color: var(--line-strong);
  }
`;

export const MenuButton = styled(IconButton)`
  display: none;

  @media (max-width: 860px) {
    display: grid;
  }
`;
