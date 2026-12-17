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
    font-weight: 600;
  }
`;

export const Actions = styled.div`
  margin-left: auto;
  display: flex;
  gap: 8px;
  flex-wrap: wrap;
  align-items: center;
`;

export const TabBody = styled.div`
  margin-top: 16px;
  max-width: 1000px;
`;

export const ErrorList = styled.ul`
  margin: 0;
  padding-left: 18px;
`;
