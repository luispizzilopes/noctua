import styled from 'styled-components';
import { TOUCH } from '../../../../styles/breakpoints';

export const Bar = styled.div`
  display: flex;
  flex-wrap: wrap;
  align-items: center;
  gap: 8px;
`;

export const Picker = styled.div`
  width: min(320px, 100%);
`;

export const Attached = styled.span`
  display: inline-flex;
  align-items: center;
  gap: 6px;
  max-width: 100%;
  height: 32px;
  padding: 0 4px 0 10px;
  font-size: 13px;
  color: var(--text);
  background: var(--panel);
  border: 1px solid var(--line-strong);
  border-radius: 8px;

  svg {
    flex-shrink: 0;
    color: var(--muted);
  }
  span {
    overflow: hidden;
    text-overflow: ellipsis;
    white-space: nowrap;
  }
`;

export const Remove = styled.button`
  display: grid;
  place-items: center;
  width: 24px;
  height: 24px;
  color: var(--muted);
  border-radius: 6px;
  transition:
    color var(--fast) var(--ease),
    background-color var(--fast) var(--ease);

  &:hover:not(:disabled) {
    color: var(--text);
    background: var(--panel2);
  }
  &:disabled {
    opacity: 0.5;
  }

  @media ${TOUCH} {
    width: 30px;
    height: 30px;
  }
`;
