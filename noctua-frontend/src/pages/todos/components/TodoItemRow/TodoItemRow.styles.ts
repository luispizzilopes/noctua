import styled from 'styled-components';
import { TOUCH } from '../../../../styles/breakpoints';

export const Row = styled.div<{ $dragging: boolean }>`
  display: flex;
  align-items: flex-start;
  gap: 12px;
  padding: 12px 14px;
  background: var(--panel);
  border: 1px solid var(--line);
  border-radius: var(--radius-sm);
  opacity: ${({ $dragging }) => ($dragging ? 0.5 : 1)};
  transition:
    border-color var(--fast) var(--ease),
    background-color var(--fast) var(--ease);

  &:hover {
    border-color: var(--line-strong);
  }
  &:hover [data-handle],
  &:focus-within [data-handle] {
    opacity: 1;
  }

  input[type='checkbox'] {
    flex-shrink: 0;
    width: 18px;
    height: 18px;
    margin: 1px 0 0;
    accent-color: var(--accent);
    cursor: pointer;
  }
`;

export const Body = styled.div`
  flex: 1;
  min-width: 0;
  display: flex;
  flex-direction: column;
  gap: 6px;
`;

export const Title = styled.button<{ $done: boolean }>`
  align-self: flex-start;
  max-width: 100%;
  padding: 0;
  text-align: left;
  background: none;
  border: 0;
  color: ${({ $done }) => ($done ? 'var(--muted)' : 'var(--text)')};
  text-decoration: ${({ $done }) => ($done ? 'line-through' : 'none')};
  text-decoration-color: var(--dim);
  overflow-wrap: anywhere;

  &:hover {
    color: var(--accent2);
  }
`;

export const Meta = styled.div`
  display: flex;
  align-items: center;
  flex-wrap: wrap;
  gap: 6px;
  font-size: 12px;
  color: var(--dim);

  svg {
    flex-shrink: 0;
  }
`;

export const When = styled.span`
  display: inline-flex;
  align-items: center;
  gap: 4px;
`;

export const Handle = styled.span`
  display: grid;
  place-items: center;
  align-self: stretch;
  margin: -4px -4px -4px -6px;
  padding: 0 2px;
  color: var(--dim);
  cursor: grab;
  opacity: 0.35;
  touch-action: none;
  transition: opacity var(--fast) var(--ease);

  @media ${TOUCH} {
    padding: 0 6px;
    opacity: 0.6;
  }
`;
