import styled from 'styled-components';

export const VariableRow = styled.div`
  display: grid;
  grid-template-columns: 1fr 1fr 1.5fr auto;
  gap: 8px;
  align-items: start;

  @media (max-width: 700px) {
    grid-template-columns: 1fr;
    padding-bottom: 12px;
    border-bottom: 1px solid var(--line);

    > button {
      justify-self: end;
    }
  }
`;
