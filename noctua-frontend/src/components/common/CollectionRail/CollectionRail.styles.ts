import styled from 'styled-components';

// Coluna de coleções (listas, quadros) ao lado do conteúdo; em telas estreitas vira uma faixa rolável acima dele.
export const Split = styled.div`
  display: grid;
  grid-template-columns: 252px minmax(0, 1fr);
  gap: 24px;
  align-items: start;

  @media (max-width: 900px) {
    grid-template-columns: minmax(0, 1fr);
    gap: 16px;
  }
`;

export const Rail = styled.nav`
  position: sticky;
  top: 0;
  display: flex;
  flex-direction: column;
  gap: 8px;
  padding: 12px;
  background: var(--bg2);
  border: 1px solid var(--line);
  border-radius: var(--radius);

  @media (max-width: 900px) {
    position: static;
  }
`;

export const Head = styled.div`
  display: flex;
  align-items: center;
  gap: 8px;
  padding: 2px 4px 4px;

  h3 {
    margin: 0;
    font-size: 12px;
    line-height: 16px;
    font-weight: 500;
    letter-spacing: 0.02em;
    color: var(--muted);
  }
  span {
    flex: 1;
    font-size: 12px;
    color: var(--dim);
  }
`;

export const Items = styled.div`
  display: flex;
  flex-direction: column;
  gap: 4px;

  @media (max-width: 900px) {
    flex-direction: row;
    overflow-x: auto;
    padding-bottom: 4px;
  }
`;

export const Item = styled.button<{ $active: boolean }>`
  display: flex;
  flex-direction: column;
  gap: 6px;
  width: 100%;
  min-width: 0;
  padding: 10px 12px;
  text-align: left;
  color: var(--text);
  background: ${({ $active }) => ($active ? 'var(--panel2)' : 'transparent')};
  border: 1px solid ${({ $active }) => ($active ? 'var(--line-strong)' : 'transparent')};
  border-radius: var(--radius-sm);
  transition:
    background-color var(--fast) var(--ease),
    border-color var(--fast) var(--ease);

  &:hover:not([aria-current='true']) {
    background: var(--panel);
    border-color: var(--line);
  }

  @media (max-width: 900px) {
    flex-shrink: 0;
    width: 200px;
  }
`;

export const Line = styled.span`
  display: flex;
  align-items: center;
  gap: 8px;
  min-width: 0;

  svg {
    flex-shrink: 0;
    color: var(--dim);
  }
`;

export const Name = styled.span<{ $active: boolean }>`
  flex: 1;
  min-width: 0;
  overflow: hidden;
  text-overflow: ellipsis;
  white-space: nowrap;
  font-weight: ${({ $active }) => ($active ? 500 : 400)};
`;

export const Badge = styled.span`
  flex-shrink: 0;
  font-size: 12px;
  color: var(--muted);
`;

export const Meta = styled.span`
  padding-left: 24px;
  font-size: 12px;
  color: var(--dim);
`;

export const Empty = styled.p`
  margin: 0;
  padding: 8px 4px;
  font-size: 13px;
  color: var(--muted);
`;
