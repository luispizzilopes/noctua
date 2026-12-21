import styled from 'styled-components';

export const Filters = styled.div`
  display: grid;
  grid-template-columns: repeat(auto-fit, minmax(180px, 1fr));
  gap: 12px;
  margin-bottom: 16px;
`;

export const Pager = styled.div`
  display: flex;
  align-items: center;
  justify-content: flex-end;
  gap: 10px;
  padding-top: 12px;
`;

export const Toolbar = styled.div`
  margin-bottom: 12px;
`;

export const DayLabel = styled.h3`
  margin: 0;
  padding: 16px 14px 6px;
  color: var(--dim);
  font-size: 12px;
  font-weight: 500;
`;
