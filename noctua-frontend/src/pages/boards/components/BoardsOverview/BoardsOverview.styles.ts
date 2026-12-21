import styled from 'styled-components';

export const Lanes = styled.div`
  display: flex;
  align-items: stretch;
  gap: 8px;
`;

export const Lane = styled.div`
  display: flex;
  flex: 1;
  flex-direction: column;
  gap: 8px;
  min-width: 0;
  min-height: 112px;
  padding: 8px;
  border: 1px solid var(--line);
  border-radius: 8px;
  background: var(--bg2);
`;

export const LaneHead = styled.div<{ $filled: boolean }>`
  display: flex;
  align-items: baseline;
  justify-content: space-between;
  gap: 4px;
  font-size: 11px;
  color: var(--muted);

  span {
    overflow: hidden;
    text-overflow: ellipsis;
    white-space: nowrap;
  }

  b {
    font-weight: 500;
    font-variant-numeric: tabular-nums;
    color: ${({ $filled }) => ($filled ? 'var(--accent2)' : 'var(--dim)')};
  }
`;

export const Bars = styled.div`
  display: flex;
  flex-direction: column;
  gap: 5px;

  i {
    display: block;
    height: 10px;
    border-radius: 3px;
    background: var(--line-strong);
  }
`;

export const More = styled.span`
  align-self: center;
  color: var(--dim);
  font-size: 11px;
`;
