import styled from 'styled-components';

export const Track = styled.button<{ $on: boolean }>`
  position: relative;
  width: 36px;
  height: 20px;
  flex-shrink: 0;
  border-radius: 20px;
  border: 1px solid var(--line);
  background: ${({ $on }) => ($on ? 'var(--accent)' : 'var(--panel2)')};
  transition:
    background-color var(--fast) var(--ease),
    border-color var(--fast) var(--ease);

  &:disabled {
    opacity: 0.55;
  }
`;

export const Knob = styled.span<{ $on: boolean }>`
  position: absolute;
  top: 2px;
  left: ${({ $on }) => ($on ? '18px' : '2px')};
  width: 14px;
  height: 14px;
  border-radius: 50%;
  background: ${({ $on }) => ($on ? 'var(--on-accent)' : 'var(--muted)')};
  transition:
    left var(--fast) var(--ease),
    background-color var(--fast) var(--ease);
`;
