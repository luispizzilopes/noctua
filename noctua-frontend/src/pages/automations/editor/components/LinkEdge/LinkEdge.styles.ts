import styled from 'styled-components';

export const Label = styled.div<{ $selected: boolean }>`
  position: absolute;
  pointer-events: all;
  background: var(--panel2);
  border: 1px solid ${({ $selected }) => ($selected ? 'var(--accent)' : 'var(--line)')};
  color: var(--muted);
  border-radius: 20px;
  padding: 1px 8px;
  font-size: 11px;
  white-space: nowrap;
  display: flex;
  gap: 6px;
  align-items: center;
`;
