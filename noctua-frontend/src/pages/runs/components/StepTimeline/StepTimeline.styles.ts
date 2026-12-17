import styled from 'styled-components';

export const Timeline = styled.ol`
  list-style: none;
  margin: 0;
  padding: 0;
  display: flex;
  flex-direction: column;
`;

export const Item = styled.li`
  position: relative;
  display: flex;
  flex-direction: column;
  gap: 6px;
  padding: 0 0 18px 22px;
  border-left: 2px solid var(--line);
  margin-left: 6px;

  &:last-child {
    border-left-color: transparent;
    padding-bottom: 0;
  }
`;

export const Dot = styled.span<{ $tone: string }>`
  position: absolute;
  left: -7px;
  top: 3px;
  width: 12px;
  height: 12px;
  border-radius: 50%;
  background: var(--${({ $tone }) => $tone});
  border: 2px solid var(--panel);
`;

export const Output = styled.pre`
  margin: 0;
  padding: 8px 10px;
  max-height: 220px;
  overflow: auto;
  white-space: pre-wrap;
  background: var(--bg2);
  border-radius: var(--radius-sm);
  font-family: var(--font-mono);
  font-size: 12px;
`;

export const Failure = styled.div`
  background: var(--err-bg);
  color: var(--err);
  border-radius: var(--radius-sm);
  padding: 8px 10px;
  font-size: 12.5px;
`;
