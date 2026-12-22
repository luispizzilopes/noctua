import styled from 'styled-components';

export const RequestLine = styled.div`
  display: grid;
  grid-template-columns: 110px minmax(0, 1fr);
  gap: 10px;
  align-items: start;

  @container (max-width: 380px) {
    grid-template-columns: 1fr;
  }
`;

export const PairRow = styled.div`
  display: grid;
  grid-template-columns: minmax(0, 1fr) minmax(0, 1.4fr) 130px auto;
  gap: 8px;
  align-items: end;

  @media (max-width: 900px) {
    grid-template-columns: minmax(0, 1fr) minmax(0, 1fr);
  }

  > button {
    justify-self: end;
  }
`;

export const ResultBox = styled.div`
  display: flex;
  flex-direction: column;
  gap: 8px;
  padding: 12px;
  background: var(--panel2);
  border: 1px solid var(--line);
  border-radius: var(--radius-sm);
  font-size: 13px;
  min-width: 0;

  pre {
    margin: 0;
    max-height: 240px;
    overflow: auto;
    white-space: pre-wrap;
    overflow-wrap: anywhere;
    font-family: var(--font-mono);
    font-size: 12px;
  }
`;

export const StatusLine = styled.div<{ $ok: boolean }>`
  display: flex;
  align-items: center;
  gap: 8px;
  font-weight: 600;
  color: ${({ $ok }) => ($ok ? 'var(--ok)' : 'var(--err)')};
`;

export const ErrorItems = styled.ul`
  margin: 0;
  padding-left: 18px;
  color: var(--err);
  font-size: 12px;
`;

export const ConditionRow = styled.div`
  display: grid;
  grid-template-columns: minmax(0, 1fr) 170px minmax(0, 1fr) auto;
  gap: 8px;
  align-items: end;

  @media (max-width: 900px) {
    grid-template-columns: minmax(0, 1fr) minmax(0, 1fr);
  }

  > button {
    justify-self: end;
  }
`;

export const LimitsGrid = styled.div`
  display: grid;
  grid-template-columns: repeat(auto-fit, minmax(180px, 1fr));
  gap: 12px;
`;

export const InsertRow = styled.div`
  display: flex;
  flex-wrap: wrap;
  align-items: center;
  gap: 6px;
`;
