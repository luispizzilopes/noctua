import styled from 'styled-components';

export const Section = styled.fieldset`
  border: 0;
  margin: 0;
  padding: 0;
  display: flex;
  flex-direction: column;
  gap: 12px;

  legend {
    padding: 0;
    margin-bottom: 4px;
    font-size: 13px;
    font-weight: 500;
  }
`;

export const SwitchRow = styled.label`
  display: flex;
  align-items: center;
  gap: 10px;
  font-size: 13px;
`;
