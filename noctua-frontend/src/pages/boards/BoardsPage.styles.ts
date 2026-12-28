import styled from 'styled-components';
import { PHONE } from '../../styles/breakpoints';

export const Scroller = styled.div`
  display: flex;
  gap: 12px;
  align-items: flex-start;
  overflow-x: auto;
  padding-bottom: 12px;
`;

export const Detail = styled.div`
  display: flex;
  flex-direction: column;
  gap: 16px;
  min-width: 0;
`;

export const BoardHead = styled.header`
  display: flex;
  align-items: flex-start;
  flex-wrap: wrap;
  gap: 12px;

  > div:first-child {
    flex: 1;
    min-width: 0;
  }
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

  @media ${PHONE} {
    > div:first-child {
      flex-basis: 100%;
    }
  }
`;
