import styled, { keyframes } from 'styled-components';
import { TOUCH } from '../../../../styles/breakpoints';

const slide = keyframes`
  from { transform: translateX(24px); opacity: 0; }
  to { transform: translateX(0); opacity: 1; }
`;

const fade = keyframes`
  from { opacity: 0; }
  to { opacity: 1; }
`;

export const Backdrop = styled.div`
  position: fixed;
  inset: 0;
  z-index: 60;
  background: rgba(0, 0, 0, 0.4);
  animation: ${fade} 160ms var(--ease);
`;

// Gaveta fixa na borda direita da tela.
export const Drawer = styled.aside`
  position: fixed;
  top: 0;
  right: 0;
  bottom: 0;
  z-index: 61;
  width: min(360px, 100vw);
  display: flex;
  flex-direction: column;
  background: var(--panel);
  border-left: 1px solid var(--line);
  box-shadow: var(--shadow);
  animation: ${slide} 200ms var(--ease);
`;

export const Header = styled.div`
  display: flex;
  align-items: center;
  justify-content: space-between;
  padding: 16px 12px 12px 20px;
  font-size: 16px;
  font-weight: 500;
`;

export const Empty = styled.div`
  padding: 4px 20px;
  color: var(--muted);
  font-size: 13px;
`;

export const Items = styled.ul`
  list-style: none;
  margin: 0;
  padding: 0 8px 12px;
  display: flex;
  flex-direction: column;
  gap: 2px;
  flex: 1;
  overflow-y: auto;
  min-height: 0;
`;

export const Item = styled.li<{ $active: boolean }>`
  display: flex;
  align-items: center;
  border-radius: 8px;
  background: ${({ $active }) => ($active ? 'var(--panel2)' : 'transparent')};

  &:hover,
  &:focus-within {
    background: var(--panel2);
  }
`;

// Os botões não têm reset global: sem isto o navegador pinta fundo, borda e padding nativos.
const bare = `
  appearance: none;
  margin: 0;
  border: 0;
  background: transparent;
`;

export const Open = styled.button`
  ${bare}
  flex: 1;
  min-width: 0;
  display: flex;
  flex-direction: column;
  gap: 2px;
  padding: 10px 12px;
  text-align: left;
  color: var(--text);
  border-radius: 8px;

  strong {
    font-weight: 500;
    font-size: 14px;
    line-height: 20px;
    overflow: hidden;
    text-overflow: ellipsis;
    white-space: nowrap;
  }
  span {
    font-size: 12px;
    line-height: 16px;
    color: var(--muted);
    overflow: hidden;
    text-overflow: ellipsis;
    white-space: nowrap;
  }
`;

// As ações só aparecem ao passar o mouse ou focar; no toque ficam sempre à vista.
export const Actions = styled.div`
  display: flex;
  flex-shrink: 0;
  padding-right: 4px;
  opacity: 0;

  ${Item}:hover &,
  ${Item}:focus-within & {
    opacity: 1;
  }

  @media (hover: none) {
    opacity: 1;
  }
`;

export const IconButton = styled.button`
  ${bare}
  display: grid;
  place-items: center;
  width: 28px;
  height: 28px;
  border-radius: 6px;
  color: var(--muted);

  &:hover {
    color: var(--text);
    background: var(--line);
  }

  @media ${TOUCH} {
    width: 36px;
    height: 36px;
  }
`;
