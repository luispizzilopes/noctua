import styled from 'styled-components';

export const Wrap = styled.span`
  display: inline-flex;
  align-items: center;
  gap: 6px;
  font-size: 12px;
  color: var(--muted);
  white-space: nowrap;
`;

const colors = {
  ok: 'var(--ok)',
  err: 'var(--err)',
  warn: 'var(--warn)',
  accent: 'var(--accent)',
  muted: 'var(--dim)',
};

export const Dot = styled.span<{ $tone: keyof typeof colors }>`
  width: 7px;
  height: 7px;
  border-radius: 50%;
  background: ${({ $tone }) => colors[$tone]};
`;
