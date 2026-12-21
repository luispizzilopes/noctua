import styled from 'styled-components';

export const Ring = styled.div<{ $complete: boolean }>`
  position: relative;
  display: grid;
  place-items: center;
  flex-shrink: 0;
  width: 52px;
  height: 52px;

  svg {
    position: absolute;
    inset: 0;
    transform: rotate(-90deg);
  }

  circle {
    fill: none;
    stroke-width: 4;
  }

  .track {
    stroke: var(--line-strong);
  }

  .value {
    stroke: ${({ $complete }) => ($complete ? 'var(--ok)' : 'var(--accent)')};
    stroke-linecap: round;
    transition: stroke-dashoffset var(--enter) var(--ease);
  }

  span {
    font-size: 12px;
    font-weight: 500;
    font-variant-numeric: tabular-nums;
    color: ${({ $complete }) => ($complete ? 'var(--ok)' : 'var(--text)')};
  }
`;

// As próximas tarefas: três linhas no máximo, para o cartão ter sempre o mesmo tamanho.
export const Next = styled.ul`
  display: flex;
  flex-direction: column;
  gap: 8px;
  margin: 0;
  padding: 0;
  list-style: none;

  li {
    display: flex;
    align-items: center;
    gap: 10px;
    min-width: 0;
    font-size: 13px;
  }

  li svg {
    flex-shrink: 0;
    color: var(--dim);
  }

  li span {
    overflow: hidden;
    text-overflow: ellipsis;
    white-space: nowrap;
  }

  li.more {
    padding-left: 23px;
    color: var(--dim);
    font-size: 12px;
  }
`;

export const Empty = styled.p<{ $done?: boolean }>`
  display: flex;
  align-items: center;
  gap: 8px;
  margin: 0;
  color: ${({ $done }) => ($done ? 'var(--ok)' : 'var(--muted)')};
  font-size: 13px;
`;
