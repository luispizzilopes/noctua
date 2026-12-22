import styled from 'styled-components';

type Tone = 'err' | 'warn' | 'none';

const color = (tone: Tone) => (tone === 'none' ? 'var(--muted)' : `var(--${tone})`);
const bg = (tone: Tone) => (tone === 'none' ? 'var(--info-bg)' : `var(--${tone}-bg)`);

export const List = styled.ul`
  display: flex;
  flex-direction: column;
  gap: 2px;
  margin: 0;
  padding: 0;
  list-style: none;
`;

export const Item = styled.li`
  display: grid;
  grid-template-columns: 40px minmax(0, 1fr) auto;
  align-items: center;
  gap: 16px;
  padding: 14px 12px;
  border-radius: var(--radius-sm);
  transition: background var(--fast) var(--ease);

  & + &::before {
    content: '';
    grid-column: 1 / -1;
    height: 0;
  }

  &:hover {
    background: var(--info-bg);
  }

  @media (max-width: 900px) {
    grid-template-columns: 40px minmax(0, 1fr);

    > :last-child {
      grid-column: 2;
    }
  }
`;

// O ícone na cor da urgência é o primeiro sinal de leitura: vencida e na última hora em vermelho, hoje em âmbar.
export const Icon = styled.span<{ $tone: Tone }>`
  display: grid;
  place-items: center;
  width: 40px;
  height: 40px;
  border-radius: 12px;
  color: ${({ $tone }) => color($tone)};
  background: ${({ $tone }) => bg($tone)};
  box-shadow: inset 0 0 0 1px color-mix(in srgb, currentColor 18%, transparent);
`;

export const Main = styled.div`
  display: flex;
  flex-direction: column;
  gap: 6px;
  min-width: 0;

  a {
    color: var(--text);
    font-size: 14.5px;
    font-weight: 600;
    text-decoration: none;
    overflow-wrap: anywhere;
  }

  a:hover {
    color: var(--accent2);
  }

  span {
    color: var(--dim);
    font-size: 12.5px;
  }
`;

export const Actions = styled.div`
  display: flex;
  flex-wrap: wrap;
  align-items: center;
  gap: 6px;
`;
