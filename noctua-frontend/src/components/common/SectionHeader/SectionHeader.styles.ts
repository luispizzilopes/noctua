import styled from 'styled-components';

export const Bar = styled.div`
  display: flex;
  flex-wrap: wrap;
  align-items: flex-end;
  justify-content: space-between;
  gap: 12px;

  h3 {
    margin: 0;
    font-size: 16px;
    line-height: 24px;
    font-weight: 500;
  }

  p {
    margin: 2px 0 0;
    max-width: 62ch;
    color: var(--muted);
    font-size: 13px;
    line-height: 1.5;
  }
`;
