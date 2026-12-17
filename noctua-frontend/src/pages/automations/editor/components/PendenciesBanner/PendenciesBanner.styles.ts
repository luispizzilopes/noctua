import styled from 'styled-components';

export const Banner = styled.div`
  display: flex;
  flex-direction: column;
  gap: 8px;
  background: var(--warn-bg);
  color: var(--warn);
  border-radius: var(--radius-sm);
  padding: 12px 14px;
  font-size: 13px;

  select {
    min-width: 220px;
  }
`;
