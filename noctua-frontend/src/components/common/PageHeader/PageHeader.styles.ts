import styled from 'styled-components';
import { PHONE } from '../../../styles/breakpoints';

export const Bar = styled.div`
  display: flex;
  align-items: flex-end;
  gap: 16px;
  flex-wrap: wrap;
  margin-bottom: 24px;

  h2 {
    margin: 0;
    font-size: 24px;
    line-height: 32px;
    font-weight: 500;
    letter-spacing: -0.01em;
  }
  p {
    margin: 4px 0 0;
    color: var(--muted);
    font-size: 14px;
  }
`;

export const Actions = styled.div`
  margin-left: auto;
  display: flex;
  align-items: center;
  gap: 8px;
  flex-wrap: wrap;

  @media ${PHONE} {
    width: 100%;
    margin-left: 0;

    > * {
      flex: 1 1 auto;
    }
  }
`;
