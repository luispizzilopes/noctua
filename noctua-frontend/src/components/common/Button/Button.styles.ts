import styled, { css, keyframes } from 'styled-components';
import { TOUCH } from '../../../styles/breakpoints';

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
    box-shadow: var(--highlight);
    &:hover:not(:disabled) {
      background: var(--accent2);
      border-color: var(--accent2);
    }
  `,
  ghost: css`
    background: var(--panel2);
    border-color: var(--line);
    color: var(--text);
    box-shadow: var(--highlight);
    &:hover:not(:disabled) {
      border-color: var(--line-strong);
    }
  `,
  ok: css`
    background: transparent;
    border-color: color-mix(in srgb, var(--ok) 40%, transparent);
    color: var(--ok);
    &:hover:not(:disabled) {
      background: var(--ok-bg);
    }
  `,
  danger: css`
    background: transparent;
    border-color: color-mix(in srgb, var(--err) 40%, transparent);
    color: var(--err);
    &:hover:not(:disabled) {
      background: var(--err-bg);
    }
  `,
};

export const StyledButton = styled.button<{ $variant: Variant; $size: Size; $fullWidth: boolean }>`
  display: inline-flex;
  align-items: center;
  justify-content: center;
  gap: 8px;
  white-space: nowrap;
  border: 1px solid transparent;
  border-radius: ${({ $size }) => ($size === 'sm' ? '6px' : '8px')};
  height: ${({ $size }) => ($size === 'sm' ? '28px' : '36px')};
  padding: 0 ${({ $size }) => ($size === 'sm' ? '10px' : '16px')};
  font-size: ${({ $size }) => ($size === 'sm' ? '13px' : '14px')};
  font-weight: 500;
  width: ${({ $fullWidth }) => ($fullWidth ? '100%' : 'auto')};
  transition:
    background-color var(--fast) var(--ease),
    border-color var(--fast) var(--ease),
    color var(--fast) var(--ease),
    transform var(--fast) var(--ease);

  ${({ $variant }) => variants[$variant]}

  &:active:not(:disabled) {
    transform: scale(0.98);
  }
  &:disabled {
    opacity: 0.5;
  }

  @media ${TOUCH} {
    min-height: ${({ $size }) => ($size === 'sm' ? '36px' : '40px')};
    min-width: ${({ $size }) => ($size === 'sm' ? '36px' : '40px')};
  }
`;
