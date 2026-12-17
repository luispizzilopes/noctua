import styled from 'styled-components';

export const Row = styled.div<{ $done: boolean; $dragging: boolean }>`
  display: flex;
  align-items: center;
  gap: 10px;
  padding: 10px 12px;
  background: var(--panel);
  border: 1px solid var(--line);
  border-radius: var(--radius-sm);
  opacity: ${({ $dragging, $done }) => ($dragging ? 0.5 : $done ? 0.65 : 1)};
  touch-action: none;
`;

export const Title = styled.button<{ $done: boolean }>`
  flex: 1;
  text-align: left;
  background: none;
  border: 0;
  padding: 0;
  text-decoration: ${({ $done }) => ($done ? 'line-through' : 'none')};
  word-break: break-word;
`;

export const Handle = styled.span`
  cursor: grab;
  color: var(--dim);
  display: grid;
  place-items: center;
`;
