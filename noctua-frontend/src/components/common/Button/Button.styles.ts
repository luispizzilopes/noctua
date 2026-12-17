import styled, { css, keyframes } from 'styled-components';

export type Variant = 'primary' | 'ghost' | 'ok' | 'danger';
export type Size = 'md' | 'sm';

const spin = keyframes`
  to { transform: rotate(360deg); }
`;

export const Spinner = styled.span`
  display: inline-block;
  width: 14px;
  height: 14px;
  border: 2px solid currentColor;
  border-top-color: transparent;
  border-radius: 50%;
  animation: ${spin} 0.65s linear infinite;
`;

const variants = {
  primary: css`
    background: var(--accent);
    border-color: var(--accent);
    color: var(--on-accent);
    font-weight: 600;
  `,
  ghost: css`
    background: var(--panel);
    border-color: var(--line);
    color: var(--text);
    &:hover:not(:disabled) {
      border-color: var(--dim);
    }
  `,
  ok: css`
    background: var(--ok-bg);
    border-color: transparent;
    color: var(--ok);
  `,
  danger: css`
    background: var(--err-bg);
    border-color: transparent;
    color: var(--err);
  `,
};

export const StyledButton = styled.button<{ $variant: Variant; $size: Size; $fullWidth: boolean }>`
  display: inline-flex;
  align-items: center;
  justify-content: center;
  gap: 6px;
  white-space: nowrap;
  border: 1px solid transparent;
  border-radius: var(--radius-sm);
  padding: ${({ $size }) => ($size === 'sm' ? '4px 9px' : '7px 12px')};
  font-size: ${({ $size }) => ($size === 'sm' ? '12.5px' : '14px')};
  width: ${({ $fullWidth }) => ($fullWidth ? '100%' : 'auto')};
  transition:
    border-color 0.15s,
    opacity 0.15s;

  ${({ $variant }) => variants[$variant]}

  &:disabled {
    opacity: 0.55;
  }
`;
