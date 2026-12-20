import styled from 'styled-components';
import { NavLink } from 'react-router-dom';

const MOBILE = '(max-width: 860px)';
const EXPANDED = '248px';
const COLLAPSED = '68px';

// Desktop: coluna fixa (recolhível para só ícones). Celular: gaveta por cima do conteúdo, com fundo escurecido.
export const Aside = styled.aside<{ $open: boolean; $compact: boolean }>`
  position: relative;
  z-index: 30;
  display: flex;
  flex-direction: column;
  width: ${({ $compact }) => ($compact ? COLLAPSED : EXPANDED)};
  padding: 16px 0 calc(12px + env(safe-area-inset-bottom));
  background: var(--sidebar);
  border-right: 1px solid var(--line);
  transition: width var(--enter) var(--ease);

  @media ${MOBILE} {
    position: fixed;
    top: 0;
    left: 0;
    z-index: 50;
    width: min(300px, 86vw);
    height: 100dvh;
    transform: translateX(${({ $open }) => ($open ? '0' : '-100%')});
    visibility: ${({ $open }) => ($open ? 'visible' : 'hidden')};
    box-shadow: ${({ $open }) => ($open ? 'var(--shadow)' : 'none')};
    transition:
      transform var(--enter) var(--ease),
      visibility 0s linear ${({ $open }) => ($open ? '0s' : 'var(--enter)')};
  }
`;

export const Top = styled.div<{ $compact: boolean }>`
  display: flex;
  align-items: center;
  justify-content: ${({ $compact }) => ($compact ? 'center' : 'space-between')};
  gap: 8px;
  padding: 0 ${({ $compact }) => ($compact ? '0' : '20px')} 16px;
`;

export const CloseButton = styled.button`
  display: none;
  place-items: center;
  width: 36px;
  height: 36px;
  color: var(--muted);
  background: transparent;
  border: 1px solid var(--line);
  border-radius: 8px;
  transition:
    background-color var(--fast) var(--ease),
    color var(--fast) var(--ease);

  &:hover {
    background: var(--panel2);
    color: var(--text);
  }

  @media ${MOBILE} {
    display: grid;
  }
`;

// Só a lista de links rola; a marca e o rodapé ficam sempre à vista, mesmo em telas baixas.
export const Nav = styled.nav`
  flex: 1;
  min-height: 0;
  display: flex;
  flex-direction: column;
  gap: 2px;
  padding: 4px 12px;
  overflow-y: auto;
  overscroll-behavior: contain;
`;

export const Label = styled.span`
  min-width: 0;
  overflow: hidden;
  text-overflow: ellipsis;
  white-space: nowrap;
`;

export const Link = styled(NavLink)<{ $compact: boolean }>`
  position: relative;
  display: flex;
  align-items: center;
  justify-content: ${({ $compact }) => ($compact ? 'center' : 'flex-start')};
  gap: 12px;
  flex-shrink: 0;
  min-height: 38px;
  padding: 0 ${({ $compact }) => ($compact ? '0' : '10px')};
  border-radius: 8px;
  color: var(--muted);
  text-decoration: none;
  transition:
    background-color var(--fast) var(--ease),
    color var(--fast) var(--ease);

  ${Label} {
    display: ${({ $compact }) => ($compact ? 'none' : 'block')};
  }
  svg {
    flex-shrink: 0;
    color: var(--dim);
    transition: color var(--fast) var(--ease);
  }
  &:hover {
    background: var(--panel);
    color: var(--text);
  }
  &.active {
    background: var(--panel2);
    color: var(--text);
    box-shadow: var(--highlight);
  }
  &.active svg {
    color: var(--accent);
  }
  /* Marca na borda da barra: mostra a página atual mesmo com só os ícones à vista. */
  &.active::before {
    content: '';
    position: absolute;
    left: -12px;
    top: 9px;
    bottom: 9px;
    width: 3px;
    background: var(--accent);
    border-radius: 0 3px 3px 0;
  }

  @media ${MOBILE} {
    min-height: 44px;
  }
`;

export const Footer = styled.div<{ $compact: boolean }>`
  display: flex;
  flex-direction: column;
  gap: 10px;
  padding: 12px 12px 0;
  border-top: 1px solid var(--line);
  font-size: 13px;
  color: var(--muted);
  ${({ $compact }) => ($compact ? 'align-items: center;' : '')}
`;

export const CollapseButton = styled.button<{ $compact: boolean }>`
  display: flex;
  align-items: center;
  justify-content: ${({ $compact }) => ($compact ? 'center' : 'flex-start')};
  gap: 12px;
  width: 100%;
  min-height: 34px;
  padding: 0 ${({ $compact }) => ($compact ? '0' : '10px')};
  font-size: 13px;
  color: var(--dim);
  background: transparent;
  border: 0;
  border-radius: 8px;
  transition:
    background-color var(--fast) var(--ease),
    color var(--fast) var(--ease);

  &:hover {
    background: var(--panel);
    color: var(--text);
  }
  svg {
    flex-shrink: 0;
  }

  @media ${MOBILE} {
    display: none;
  }
`;

export const Backdrop = styled.div<{ $open: boolean }>`
  display: none;

  @media ${MOBILE} {
    display: block;
    position: fixed;
    inset: 0;
    z-index: 40;
    background: rgba(0, 0, 0, 0.55);
    opacity: ${({ $open }) => ($open ? 1 : 0)};
    pointer-events: ${({ $open }) => ($open ? 'auto' : 'none')};
    transition: opacity var(--enter) var(--ease);
  }
`;
