import styled, { css, keyframes } from 'styled-components';
import { Link as RouterLink } from 'react-router-dom';

export const Line = styled.div`
  display: flex;
  align-items: center;
  gap: 8px;
  min-height: 22px;
  line-height: 20px;

  svg {
    flex-shrink: 0;
  }
`;

export const Dot = styled.span<{ $tone: 'ok' | 'warn' | 'err' | 'dim' }>`
  width: 6px;
  height: 6px;
  margin: 0 5px;
  flex-shrink: 0;
  border-radius: 50%;
  background: var(--${({ $tone }) => $tone});
`;

export const FixLink = styled(RouterLink)`
  margin-left: auto;
  font-size: 12px;
`;

// O rodapé empilha dois blocos: Claude e fila, e a linha de ícones (uso do plano e perfil de git).
export const Stack = styled.div`
  position: relative;
  display: flex;
  flex-direction: column;
  gap: 10px;
`;

export const Group = styled.div`
  flex: 1;
  min-width: 0;
  display: flex;
  flex-direction: column;
  gap: 2px;
  padding: 8px 10px;
  background: var(--panel);
  border: 1px solid var(--line);
  border-radius: 10px;
`;

export const UsageHead = styled.div`
  display: flex;
  align-items: center;
  justify-content: space-between;
  gap: 8px;
  font-size: 12px;
  color: var(--dim);

  > span:first-child {
    display: flex;
    align-items: center;
    gap: 8px;
    color: var(--text);
    font-weight: 500;
  }
`;

const spin = keyframes`
  to {
    transform: rotate(360deg);
  }
`;

export const RefreshButton = styled.button`
  display: inline-grid;
  place-items: center;
  width: 24px;
  height: 24px;
  color: var(--muted);
  background: transparent;
  border: 1px solid var(--line);
  border-radius: 6px;
  transition:
    background-color var(--fast) var(--ease),
    color var(--fast) var(--ease);

  &:hover:not(:disabled) {
    background: var(--panel2);
    color: var(--text);
  }
  &:disabled {
    opacity: 0.6;
  }

  .spin {
    animation: ${spin} 800ms linear infinite;
  }

  @media (prefers-reduced-motion: reduce) {
    .spin {
      animation-duration: 2s;
    }
  }
`;

export const UsageError = styled.span`
  font-size: 11.5px;
  line-height: 16px;
  color: var(--err);
`;

export const Divider = styled.div`
  height: 1px;
  background: var(--line);
`;

export const Icons = styled.div`
  display: flex;
  align-items: center;
  gap: 8px;
  min-width: 0;
`;

export const UsageAnchor = styled.div<{ $compact?: boolean }>`
  flex-shrink: 0;
  margin-left: auto;
  ${({ $compact }) => ($compact ? 'position: relative; margin-left: 0;' : '')}
`;

// Barra recolhida: o rodapé vira uma coluna de ícones de 40 px.
export const CompactStack = styled.div`
  display: flex;
  flex-direction: column;
  align-items: center;
  gap: 8px;
`;

const miniBox = css`
  display: grid;
  place-items: center;
  width: 40px;
  height: 40px;
  background: var(--panel);
  border: 1px solid var(--line);
  border-radius: 10px;
`;

export const CompactBadge = styled.div`
  ${miniBox}
`;

export const CompactLink = styled(RouterLink)`
  ${miniBox}
  text-decoration: none;

  &:hover,
  &:focus-visible {
    background: var(--panel2);
    border-color: var(--line-strong);
  }
`;

export const UsageTrigger = styled.button`
  position: relative;
  display: grid;
  place-items: center;
  width: 40px;
  height: 40px;
  background: var(--panel);
  border: 1px solid var(--line);
  border-radius: 10px;
  transition:
    background-color var(--fast) var(--ease),
    border-color var(--fast) var(--ease);

  &:hover,
  &:focus-visible {
    background: var(--panel2);
    border-color: var(--line-strong);
  }
`;

// Abre exatamente acima do ícone do Claude (ao passar o mouse ou focar), com a seta apontando para ele.
export const Popover = styled.div<{ $arrow: 'left' | 'right'; $compact?: boolean }>`
  position: absolute;
  ${({ $compact }) =>
    $compact
      ? css`
          left: calc(100% + 18px);
          bottom: 0;
          width: 264px;
        `
      : css`
          left: 0;
          right: 0;
          bottom: calc(100% + 10px);
        `}
  display: flex;
  flex-direction: column;
  gap: 12px;
  padding: 14px;
  background: var(--panel);
  border: 1px solid var(--line-strong);
  border-radius: 12px;
  box-shadow: var(--shadow);
  visibility: hidden;
  opacity: 0;
  transform: translateY(4px);
  transition:
    opacity var(--fast) var(--ease),
    transform var(--fast) var(--ease),
    visibility var(--fast) var(--ease);

  &::after {
    content: '';
    position: absolute;
    ${({ $arrow, $compact }) =>
      $compact
        ? css`
            left: -6px;
            bottom: 15px;
            border-left: 1px solid var(--line-strong);
            border-bottom: 1px solid var(--line-strong);
          `
        : css`
            ${$arrow === 'left' ? 'left: 14px;' : 'right: 14px;'}
            bottom: -6px;
            border-right: 1px solid var(--line-strong);
            border-bottom: 1px solid var(--line-strong);
          `}
    width: 10px;
    height: 10px;
    background: var(--panel);
    transform: rotate(45deg);
  }

  /* Ponte invisível sobre o vão entre o ícone e o painel, para o mouse chegar ao botão de atualizar sem fechá-lo. */
  ${({ $compact }) =>
    $compact
      ? css`
          &::before {
            content: '';
            position: absolute;
            left: -20px;
            top: 0;
            bottom: 0;
            width: 20px;
          }
        `
      : ''}

  ${UsageAnchor}:hover &,
  ${UsageAnchor}:focus-within & {
    visibility: visible;
    opacity: 1;
    transform: none;
  }
`;

export const Updated = styled.span`
  font-size: 11.5px;
  line-height: 16px;
  color: var(--dim);
`;
