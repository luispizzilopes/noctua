import styled from 'styled-components';

export { Field, Hint } from '../Input/Input.styles';

export const StyledTextarea = styled.textarea<{ $invalid: boolean }>`
  width: 100%;
  min-height: 90px;
  resize: vertical;
  background: var(--bg2);
  border: 1px solid ${({ $invalid }) => ($invalid ? 'var(--err)' : 'var(--line)')};
  border-radius: var(--radius-sm);
  padding: 8px 10px;
  font-family: var(--font-mono);
  font-size: 12.5px;

  &:focus {
    outline: none;
    border-color: var(--accent);
  }
`;
