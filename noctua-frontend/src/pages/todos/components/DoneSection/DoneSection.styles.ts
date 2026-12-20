import styled from 'styled-components';

export const Section = styled.section`
  display: flex;
  flex-direction: column;
  gap: 8px;
`;

export const Toggle = styled.button`
  display: flex;
  align-items: center;
  gap: 8px;
  align-self: flex-start;
  padding: 4px 6px 4px 0;
  font-size: 13px;
  font-weight: 500;
  color: var(--muted);
  background: none;
  border: 0;

  &:hover {
    color: var(--text);
  }
  span {
    font-weight: 400;
    color: var(--dim);
  }
`;

export const Items = styled.div`
  display: flex;
  flex-direction: column;
  gap: 8px;
`;
