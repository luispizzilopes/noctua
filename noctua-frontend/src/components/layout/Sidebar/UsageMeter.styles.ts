import styled from 'styled-components';

export const Meter = styled.div`
  display: flex;
  flex-direction: column;
  gap: 6px;
`;

export const Head = styled.div`
  display: flex;
  align-items: baseline;
  justify-content: space-between;
  gap: 8px;
  font-size: 12px;
  line-height: 16px;
  color: var(--muted);

  strong {
    font-weight: 500;
    color: var(--text);
    font-variant-numeric: tabular-nums;
  }
`;

export const Track = styled.div`
  height: 4px;
  overflow: hidden;
  background: var(--panel2);
  border-radius: 2px;
`;

export const Fill = styled.div<{ $level: 'ok' | 'warn' | 'err' }>`
  height: 100%;
  background: ${({ $level }) => ($level === 'ok' ? 'var(--accent)' : `var(--${$level})`)};
  border-radius: 2px;
  transition:
    width var(--enter) var(--ease),
    background-color var(--enter) var(--ease);
`;

export const Hint = styled.span`
  font-size: 11.5px;
  line-height: 16px;
  color: var(--dim);
`;
