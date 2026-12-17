import styled from 'styled-components';

export const Brand = styled.div`
  display: flex;
  align-items: center;
  gap: 10px;

  svg {
    width: 30px;
    height: 30px;
  }
  b {
    font-size: 17px;
    letter-spacing: 0.2px;
  }
  small {
    display: block;
    color: var(--muted);
    font-size: 11px;
    margin-top: -2px;
  }
`;
