import styled from 'styled-components';

export const Grid = styled.div`
  display: grid;
  grid-template-columns: repeat(auto-fit, minmax(160px, 1fr));
  gap: 16px;
  margin-bottom: 16px;
`;

export const Two = styled.div`
  display: grid;
  grid-template-columns: repeat(auto-fit, minmax(340px, 1fr));
  gap: 16px;
  margin-bottom: 16px;
`;

export const Stat = styled.div`
  display: flex;
  flex-direction: column;
  gap: 2px;

  strong {
    font-size: 26px;
    font-weight: 700;
  }
  span {
    color: var(--muted);
    font-size: 12.5px;
  }
`;
