import styled from 'styled-components';

export const Block = styled.div`
  background: var(--panel2);
  border: 1px solid var(--line);
  border-radius: var(--radius-sm);
  padding: 12px;
  display: flex;
  flex-direction: column;
  gap: 8px;
`;

export const Instruction = styled.pre`
  margin: 4px 0 0;
  padding: 8px;
  max-height: 180px;
  overflow: auto;
  white-space: pre-wrap;
  background: var(--bg2);
  border-radius: var(--radius-sm);
  font-family: var(--font-mono);
  font-size: 12px;
`;

export const Warning = styled.div`
  background: var(--warn-bg);
  color: var(--warn);
  border-radius: var(--radius-sm);
  padding: 8px 10px;
  font-size: 12.5px;
`;

export const Danger = styled(Warning)`
  background: var(--err-bg);
  color: var(--err);
`;

export const FileInput = styled.input`
  font-size: 13px;
`;
