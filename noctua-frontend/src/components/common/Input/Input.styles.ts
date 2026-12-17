import styled from 'styled-components';

export const Field = styled.label`
  display: flex;
  flex-direction: column;
  gap: 6px;
  font-size: 13px;
  color: var(--muted);
`;

export const StyledInput = styled.input<{ $invalid: boolean }>`
  width: 100%;
  height: 36px;
  background: var(--panel2);
  border: 1px solid ${({ $invalid }) => ($invalid ? 'var(--err)' : 'var(--line)')};
  border-radius: 8px;
  padding: 0 12px;
  font-size: 14px;
  transition: border-color var(--fast) var(--ease);

  &::placeholder {
    color: var(--dim);
  }
  &:hover {
    border-color: var(--line-strong);
  }
  &:focus {
    outline: none;
    border-color: var(--accent);
    box-shadow: 0 0 0 3px var(--accent-bg);
  }
`;

export const Hint = styled.span<{ $error?: boolean }>`
  font-size: 12px;
  line-height: 16px;
  color: ${({ $error }) => ($error ? 'var(--err)' : 'var(--dim)')};
`;
