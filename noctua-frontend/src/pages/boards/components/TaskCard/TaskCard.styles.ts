import styled from 'styled-components';

export const Card = styled.div<{ $placeholder: boolean; $overlay: boolean }>`
  background: var(--panel);
  border: 1px solid var(--line);
  border-radius: 10px;
  padding: 12px;
  display: flex;
  flex-direction: column;
  gap: 8px;
  cursor: ${({ $overlay }) => ($overlay ? 'grabbing' : 'grab')};
  /* Deslizar o dedo rola o quadro; segurar arrasta o cartão (TouchSensor em useKanbanDrag). */
  touch-action: manipulation;
  -webkit-touch-callout: none;
  user-select: none;
  transition:
    border-color var(--fast) var(--ease),
    box-shadow var(--fast) var(--ease),
    opacity var(--fast) var(--ease);

  &:hover {
    border-color: var(--line-strong);
  }

  /* O cartão original vira um vazio tracejado: mostra onde ele vai cair. */
  ${({ $placeholder }) =>
    $placeholder &&
    `
    opacity: 0.4;
    border-style: dashed;
    border-color: var(--line-strong);
    background: transparent;
  `}

  /* O clone que acompanha o cursor flutua: sombra, leve escala e inclinação. */
  ${({ $overlay }) =>
    $overlay &&
    `
    border-color: var(--accent);
    box-shadow: 0 16px 32px rgba(0, 0, 0, 0.4);
    transform: scale(1.03) rotate(1.5deg);
  `}
`;

export const Title = styled.div`
  font-weight: 500;
  font-size: 13.5px;
  line-height: 18px;
  word-break: break-word;
`;

export const Meta = styled.div`
  display: flex;
  flex-wrap: wrap;
  gap: 4px;
`;
