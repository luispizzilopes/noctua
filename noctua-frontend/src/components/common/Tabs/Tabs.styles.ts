import styled from 'styled-components';

export const List = styled.div`
  display: flex;
  gap: 24px;
  /* A linha de base é uma sombra interna e o sublinhado da aba ativa fica dentro da barra: com overflow-x o CSS liga também a
     rolagem vertical, e um sublinhado que passasse 1px da borda criava uma barra de rolagem em cima das abas. */
  box-shadow: inset 0 -1px 0 var(--line);
  overflow-x: auto;
  overflow-y: hidden;
`;

export const Tab = styled.button<{ $active: boolean }>`
  position: relative;
  background: none;
  border: 0;
  color: ${({ $active }) => ($active ? 'var(--text)' : 'var(--muted)')};
  padding: 10px 0;
  white-space: nowrap;
  transition: color var(--fast) var(--ease);

  &::after {
    content: '';
    position: absolute;
    left: 0;
    right: 0;
    bottom: 0;
    height: 2px;
    background: ${({ $active }) => ($active ? 'var(--accent)' : 'transparent')};
    border-radius: 2px;
  }

  &:hover {
    color: var(--text);
  }
`;
