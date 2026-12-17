import styled from 'styled-components';

export { Field, Hint } from '../Input/Input.styles';

export const StyledSelect = styled.select`
  width: 100%;
  background: var(--bg2);
  border: 1px solid var(--line);
  border-radius: var(--radius-sm);
  padding: 8px 10px;
  font-size: 14px;

  &:focus {
    outline: none;
    border-color: var(--accent);
  }
`;
