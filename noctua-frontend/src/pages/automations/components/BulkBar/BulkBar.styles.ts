import styled from 'styled-components';

export const Bar = styled.div`
  display: flex;
  align-items: center;
  flex-wrap: wrap;
  gap: 8px 12px;
  padding: 10px 12px;
  margin-bottom: 12px;
  background: var(--panel);
  border: 1px solid var(--line-strong);
  border-radius: var(--radius);
`;

export const Summary = styled.div`
  display: flex;
  flex-direction: column;
  min-width: 140px;
  font-size: 13px;

  small {
    color: var(--dim);
    font-size: 12px;
  }
`;

export const Group = styled.div`
  display: flex;
  align-items: center;
  gap: 6px;

  > * {
    min-width: 0;
  }
`;

export const Divider = styled.span`
  width: 1px;
  align-self: stretch;
  background: var(--line);
`;
