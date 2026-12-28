import styled from 'styled-components';
import { PHONE } from '../../../../styles/breakpoints';

export const Viewport = styled.div`
  height: 460px;
  overflow: auto;
  background: var(--bg2);
  border: 1px solid var(--line);
  border-radius: var(--radius-sm);
  padding: 8px 10px;
  font-family: var(--font-mono);
  font-size: 12px;

  @media ${PHONE} {
    height: min(460px, 60dvh);
  }
`;

export const Line = styled.div<{ $tone: string }>`
  display: grid;
  grid-template-columns: 68px 92px 1fr;
  gap: 8px;
  padding: 1px 0;
  color: ${({ $tone }) => ($tone === 'text' ? 'var(--text)' : `var(--${$tone})`)};
  white-space: pre-wrap;
  word-break: break-word;

  time {
    color: var(--dim);
  }
  span:nth-child(2) {
    color: var(--muted);
  }

  @media ${PHONE} {
    grid-template-columns: auto minmax(0, 1fr);
    padding: 3px 0;

    > :nth-child(3) {
      grid-column: 1 / -1;
    }
  }
`;

export const Bar = styled.div`
  display: flex;
  align-items: center;
  gap: 8px;
  flex-wrap: wrap;
  margin-bottom: 8px;
`;
