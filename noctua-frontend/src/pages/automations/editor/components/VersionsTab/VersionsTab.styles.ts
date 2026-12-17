import styled from 'styled-components';

export const DiffBox = styled.div`
  display: flex;
  flex-direction: column;
  gap: 6px;
  background: var(--panel2);
  border: 1px solid var(--line);
  border-radius: var(--radius-sm);
  padding: 10px 12px;
`;

export const FieldLine = styled.div`
  display: flex;
  flex-wrap: wrap;
  gap: 8px;
  align-items: baseline;
  font-size: 12.5px;
`;

export const Before = styled.span`
  color: var(--err);
  background: var(--err-bg);
  border-radius: 4px;
  padding: 0 6px;
  font-family: var(--font-mono);
  text-decoration: line-through;
  word-break: break-all;
`;

export const After = styled.span`
  color: var(--ok);
  background: var(--ok-bg);
  border-radius: 4px;
  padding: 0 6px;
  font-family: var(--font-mono);
  word-break: break-all;
`;
