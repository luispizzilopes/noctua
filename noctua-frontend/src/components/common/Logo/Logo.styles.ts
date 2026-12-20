import styled from 'styled-components';

export const Brand = styled.div`
  display: flex;
  align-items: center;
  gap: 8px;
  color: var(--text);

  b {
    font-size: 17px;
    font-weight: 500;
    line-height: 1;
    letter-spacing: 0.01em;
  }
  b.sr-only {
    position: absolute;
    width: 1px;
    height: 1px;
    overflow: hidden;
    clip-path: inset(50%);
    white-space: nowrap;
  }
`;
