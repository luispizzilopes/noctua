import styled from 'styled-components';

export const Field = styled.label`
  display: flex;
  flex-direction: column;
  gap: 6px;
  font-size: 12.5px;
  color: var(--muted);
`;

export const StyledInput = styled.input<{ $invalid: boolean }>`
  width: 100%;
  background: var(--bg2);
  border: 1px solid ${({ $invalid }) => ($invalid ? 'var(--err)' : 'var(--line)')};
  border-radius: var(--radius-sm);
  padding: 8px 10px;
  font-size: 14px;

  &:focus {
    outline: none;
    border-color: var(--accent);
  }
`;

export const Hint = styled.span<{ $error?: boolean }>`
  font-size: 12px;
  color: ${({ $error }) => ($error ? 'var(--err)' : 'var(--dim)')};
`;
