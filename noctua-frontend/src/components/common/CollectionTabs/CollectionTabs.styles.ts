import styled from 'styled-components';
import { PHONE } from '../../../styles/breakpoints';

export const Wrap = styled.nav`
  display: flex;
  align-items: center;
  gap: 12px;
  min-width: 0;

  @media ${PHONE} {
    gap: 4px;
  }
`;

// A faixa rola na horizontal quando há muitas abas; a máscara nas pontas avisa que tem mais para os lados.
export const Strip = styled.div`
  flex: 1;
  min-width: 0;
  overflow-x: auto;
  scrollbar-width: none;
  mask-image: linear-gradient(
    to right,
    transparent 0,
    #000 12px,
    #000 calc(100% - 12px),
    transparent 100%
  );

  &::-webkit-scrollbar {
    display: none;
  }
`;

export const Track = styled.div`
  display: flex;
  gap: 6px;
  width: max-content;
  min-width: 100%;
  padding: 2px 12px 2px 2px;
`;

export const Tab = styled.button<{ $active: boolean; $percent: number | null }>`
  position: relative;
  display: inline-flex;
  align-items: center;
  gap: 8px;
  height: 40px;
  padding: 0 14px;
  overflow: hidden;
  border: 1px solid ${({ $active }) => ($active ? 'var(--line-strong)' : 'var(--line)')};
  border-radius: var(--radius-sm);
  background: ${({ $active }) => ($active ? 'var(--panel2)' : 'var(--panel)')};
  color: ${({ $active }) => ($active ? 'var(--text)' : 'var(--muted)')};
  font-size: 14px;
  font-weight: ${({ $active }) => ($active ? 500 : 400)};
  white-space: nowrap;
  cursor: pointer;
  transition:
    background-color var(--fast) var(--ease),
    border-color var(--fast) var(--ease),
    color var(--fast) var(--ease);

  svg {
    flex-shrink: 0;
    color: ${({ $active }) => ($active ? 'var(--accent2)' : 'var(--dim)')};
  }

  /* Linha fina de progresso na base da aba (listas); sem progresso, só marca a aba ativa. */
  &::after {
    content: '';
    position: absolute;
    left: 0;
    bottom: 0;
    height: 2px;
    width: ${({ $percent, $active }) => ($percent !== null ? `${$percent}%` : $active ? '100%' : '0')};
    background: ${({ $percent, $active }) =>
      $percent === 100
        ? 'var(--ok)'
        : $active || $percent !== null
          ? 'var(--accent)'
          : 'transparent'};
    opacity: ${({ $active }) => ($active ? 1 : 0.6)};
  }

  &:hover:not([aria-selected='true']) {
    color: var(--text);
    border-color: var(--line-strong);
  }
`;

export const Name = styled.span`
  max-width: 220px;
  overflow: hidden;
  text-overflow: ellipsis;
`;

export const Count = styled.span`
  color: var(--dim);
  font-size: 12px;
  font-variant-numeric: tabular-nums;
`;

export const Meta = styled.span`
  color: var(--dim);
  font-size: 12px;
`;

export const Create = styled.button`
  display: inline-flex;
  flex-shrink: 0;
  align-items: center;
  gap: 6px;
  height: 40px;
  padding: 0 14px;
  border: 1px dashed var(--line-strong);
  border-radius: var(--radius-sm);
  background: transparent;
  color: var(--muted);
  font-size: 13px;
  cursor: pointer;
  transition:
    color var(--fast) var(--ease),
    border-color var(--fast) var(--ease),
    background-color var(--fast) var(--ease);

  &:hover {
    color: var(--text);
    border-color: var(--accent);
    background: var(--accent-bg);
  }
`;

export const Empty = styled.p`
  margin: 0;
  padding: 10px 4px;
  font-size: 13px;
  color: var(--muted);
`;

export const ShowAll = styled.button`
  display: inline-flex;
  flex-shrink: 0;
  align-items: center;
  gap: 6px;
  height: 40px;
  padding: 0 12px;
  border: 0;
  border-right: 1px solid var(--line);
  background: transparent;
  color: var(--muted);
  font-size: 13px;
  cursor: pointer;
  transition: color var(--fast) var(--ease);

  &:hover {
    color: var(--text);
  }
`;

// Texto dos botões das pontas. No telefone sai da tela (sobra espaço para as abas), mas segue como nome acessível.
export const Label = styled.span`
  @media ${PHONE} {
    position: absolute;
    width: 1px;
    height: 1px;
    overflow: hidden;
    clip-path: inset(50%);
    white-space: nowrap;
  }
`;
