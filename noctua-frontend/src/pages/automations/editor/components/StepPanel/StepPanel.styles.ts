import styled from 'styled-components';

export const FieldRow = styled.div`
  display: grid;
  grid-template-columns: 1fr 1fr 1.4fr auto;
  gap: 8px;
  align-items: start;

  @media (max-width: 700px) {
    grid-template-columns: 1fr;
  }
`;

export const DangerBox = styled.div`
  display: flex;
  flex-direction: column;
  gap: 8px;
  background: var(--err-bg);
  border: 1px solid var(--err);
  border-radius: var(--radius-sm);
  padding: 12px;
  font-size: 13px;

  strong {
    color: var(--err);
  }
`;

export const PanelBox = styled.div`
  display: flex;
  flex-direction: column;
  gap: 14px;
`;

export const Body = styled.div`
  display: flex;
  flex-direction: column;
  gap: 14px;
  padding-top: 14px;
`;
