import styled from 'styled-components';

export const Box = styled.header`
  display: flex;
  flex-direction: column;
  gap: 12px;
`;

export const Top = styled.div`
  display: flex;
  align-items: flex-start;
  gap: 12px;

  h3 {
    margin: 0;
    font-size: 20px;
    line-height: 28px;
    font-weight: 500;
    letter-spacing: -0.01em;
    overflow-wrap: anywhere;
  }
  p {
    margin: 2px 0 0;
    font-size: 13px;
    color: var(--muted);
  }
  > div {
    flex: 1;
    min-width: 0;
  }
`;

export const Progress = styled.div`
  display: flex;
  align-items: center;
  gap: 12px;

  span {
    flex-shrink: 0;
    min-width: 36px;
    text-align: right;
    font-size: 12px;
    color: var(--muted);
  }
`;
