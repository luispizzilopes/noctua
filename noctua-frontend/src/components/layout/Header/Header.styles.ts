import styled from 'styled-components';

export const Bar = styled.header`
  display: flex;
  align-items: center;
  gap: 12px;
  height: 64px;
  padding: 0 32px;
  border-bottom: 1px solid var(--line);
  background: var(--bg);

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

export const Clock = styled.time`
  display: flex;
  align-items: baseline;
  flex-wrap: wrap;
  gap: 0 8px;
  min-width: 0;
  font-size: 14px;
  line-height: 24px;
  color: var(--muted);
  font-variant-numeric: tabular-nums;

  strong {
    color: var(--text);
    font-weight: 500;
    text-transform: capitalize;
  }

  @media (max-width: 520px) {
    span:nth-of-type(1) {
      display: none;
    }
    span:nth-of-type(2) {
      display: none;
    }
  }
`;
