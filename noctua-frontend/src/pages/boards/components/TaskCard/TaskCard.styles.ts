import styled from 'styled-components';

export const Card = styled.div<{ $dragging: boolean }>`
  background: var(--panel);
  border: 1px solid var(--line);
  border-radius: var(--radius-sm);
  padding: 10px 12px;
  display: flex;
  flex-direction: column;
  gap: 6px;
  cursor: grab;
  opacity: ${({ $dragging }) => ($dragging ? 0.5 : 1)};
  touch-action: none;

  &:hover {
    border-color: var(--dim);
  }
`;

export const Title = styled.div`
  font-weight: 600;
  font-size: 13px;
  word-break: break-word;
`;

export const Meta = styled.div`
  display: flex;
  flex-wrap: wrap;
  gap: 4px;
`;
