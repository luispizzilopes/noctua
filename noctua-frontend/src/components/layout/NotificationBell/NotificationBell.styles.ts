import styled, { keyframes } from 'styled-components';
import { PHONE } from '../../../styles/breakpoints';

const rise = keyframes`
  from { opacity: 0; transform: translateY(-4px); }
  to { opacity: 1; transform: translateY(0); }
`;

export const Wrapper = styled.div`
  position: relative;
`;

export const Trigger = styled.button<{ $unread: boolean }>`
  position: relative;
  display: grid;
  place-items: center;
  width: 36px;
  height: 36px;
  color: ${({ $unread }) => ($unread ? 'var(--text)' : 'var(--muted)')};
  background: transparent;
  border: 1px solid var(--line);
  border-radius: 8px;
  transition:
    background-color var(--fast) var(--ease),
    color var(--fast) var(--ease),
    border-color var(--fast) var(--ease);

  &:hover {
    background: var(--panel2);
    color: var(--text);
    border-color: var(--line-strong);
  }
`;

// Contador: pílula âmbar que cresce com os dígitos (1, 12, 99+), sem quebrar nem cortar o número.
export const Badge = styled.span`
  position: absolute;
  top: -6px;
  right: -6px;
  display: inline-flex;
  align-items: center;
  justify-content: center;
  min-width: 18px;
  height: 18px;
  padding: 0 5px;
  font-size: 11px;
  line-height: 1;
  font-weight: 500;
  font-variant-numeric: tabular-nums;
  white-space: nowrap;
  color: var(--on-accent);
  background: var(--accent);
  border-radius: 9px;
  box-shadow: 0 0 0 2px var(--bg);
  pointer-events: none;
`;

export const Dropdown = styled.div`
  position: absolute;
  right: 0;
  top: 44px;
  z-index: 60;
  display: flex;
  flex-direction: column;
  width: 380px;
  max-width: calc(100vw - 32px);
  max-height: min(480px, calc(100vh - 96px));
  background: var(--panel);
  border: 1px solid var(--line-strong);
  border-radius: 12px;
  box-shadow: var(--shadow);
  overflow: hidden;
  animation: ${rise} 180ms var(--ease);

  @media ${PHONE} {
    position: fixed;
    top: 60px;
    right: 8px;
    left: 8px;
    width: auto;
    max-width: none;
    max-height: calc(100dvh - 76px);
  }
`;

export const DropHead = styled.div`
  display: flex;
  align-items: center;
  justify-content: space-between;
  gap: 12px;
  flex-shrink: 0;
  padding: 12px 16px;
  border-bottom: 1px solid var(--line);
  font-size: 14px;
  font-weight: 500;

  button {
    background: none;
    border: 0;
    padding: 0;
    font-size: 12.5px;
    font-weight: 400;
    color: var(--muted);
    transition: color var(--fast) var(--ease);
  }
  button:hover {
    color: var(--text);
  }
`;

// A lista rola sozinha; cabeçalho e rodapé ficam fixos.
export const List = styled.div`
  flex: 1;
  min-height: 0;
  overflow-y: auto;
  overscroll-behavior: contain;
  padding: 4px;
`;

export const Entry = styled.button<{ $unread: boolean }>`
  position: relative;
  display: flex;
  flex-direction: column;
  gap: 2px;
  width: 100%;
  text-align: left;
  background: transparent;
  border: 0;
  border-radius: 8px;
  padding: 10px 12px 10px 24px;
  transition: background-color var(--fast) var(--ease);

  &:hover {
    background: var(--panel2);
  }

  /* Não lida: ponto âmbar à esquerda, sem tingir o fundo. */
  &::before {
    content: '';
    position: absolute;
    left: 10px;
    top: 17px;
    width: 6px;
    height: 6px;
    border-radius: 50%;
    background: ${({ $unread }) => ($unread ? 'var(--accent)' : 'transparent')};
  }
`;

export const EntryTop = styled.div`
  display: flex;
  align-items: baseline;
  justify-content: space-between;
  gap: 12px;

  strong {
    min-width: 0;
    font-size: 13.5px;
    line-height: 20px;
    font-weight: 500;
    overflow: hidden;
    text-overflow: ellipsis;
    white-space: nowrap;
  }

  time {
    flex-shrink: 0;
    font-size: 12px;
    color: var(--dim);
    white-space: nowrap;
  }
`;

export const Message = styled.span`
  display: -webkit-box;
  -webkit-line-clamp: 2;
  -webkit-box-orient: vertical;
  overflow: hidden;
  font-size: 13px;
  line-height: 18px;
  color: var(--muted);
`;

export const Foot = styled.div`
  flex-shrink: 0;
  padding: 10px 16px;
  border-top: 1px solid var(--line);
  text-align: center;
  font-size: 13px;
`;

export const Empty = styled.div`
  display: flex;
  flex-direction: column;
  align-items: center;
  gap: 8px;
  padding: 32px 16px;
  color: var(--dim);
  font-size: 13px;
`;
