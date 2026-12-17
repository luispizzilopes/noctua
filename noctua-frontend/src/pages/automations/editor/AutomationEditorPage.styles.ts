import styled from 'styled-components';

export const Header = styled.div`
  display: flex;
  align-items: center;
  gap: 12px;
  flex-wrap: wrap;
  margin-bottom: 16px;

  h2 {
    margin: 0;
    font-size: 17px;
    font-weight: 500;
  }
`;

export const Actions = styled.div`
  margin-left: auto;
  display: flex;
  gap: 8px;
  flex-wrap: wrap;
  align-items: center;
`;

export const TabBody = styled.div<{ $full: boolean }>`
  margin-top: 16px;
  max-width: ${({ $full }) => ($full ? 'none' : '1000px')};
`;

export const ErrorList = styled.ul`
  margin: 0;
  padding-left: 18px;
`;
