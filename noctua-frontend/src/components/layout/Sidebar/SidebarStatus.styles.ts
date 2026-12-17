import styled from 'styled-components';
import { Link as RouterLink } from 'react-router-dom';

export const Line = styled.div`
  display: flex;
  align-items: center;
  gap: 8px;
  min-height: 24px;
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

// O rodapé empilha três blocos separados por um respiro de 16px: Claude e fila, uso do plano e perfil de git.
export const Stack = styled.div`
  display: flex;
  flex-direction: column;
  gap: 16px;
`;

export const Group = styled.div`
  display: flex;
  flex-direction: column;
  gap: 8px;
`;

export const UsageHead = styled.div`
  display: flex;
  align-items: center;
  justify-content: space-between;
  gap: 8px;
  font-size: 12px;
  color: var(--dim);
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
