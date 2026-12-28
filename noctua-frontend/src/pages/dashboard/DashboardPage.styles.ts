import styled from 'styled-components';

// Quatro números compactos ao lado do bloco principal "Agora", que ocupa o dobro da largura.
export const Top = styled.div`
  display: grid;
  grid-template-columns: repeat(4, minmax(0, 1fr));
  grid-auto-rows: minmax(104px, auto);
  gap: 16px;
  margin-bottom: 16px;

  @media (max-width: 1100px) {
    grid-template-columns: repeat(2, minmax(0, 1fr));
  }
  @media (max-width: 560px) {
    grid-auto-rows: minmax(92px, auto);
    gap: 10px;
  }
`;

export const Now = styled.div<{ $live: boolean }>`
  grid-column: span 2;
  grid-row: span 2;
  display: flex;
  flex-direction: column;
  justify-content: space-between;
  gap: 24px;
  padding: 24px;
  background: var(--panel);
  border: 1px solid
    ${({ $live }) => ($live ? 'color-mix(in srgb, var(--accent) 35%, var(--line))' : 'var(--line)')};
  border-radius: var(--radius);
  transition: border-color var(--enter) var(--ease);

  @media (max-width: 560px) {
    grid-row: auto;
    padding: 20px;
  }
`;

export const NowHead = styled.div`
  display: flex;
  align-items: center;
  gap: 12px;
  color: var(--muted);
`;

export const NowFigure = styled.div`
  font-size: 40px;
  line-height: 44px;
  font-weight: 500;
  letter-spacing: -0.02em;

  small {
    display: block;
    margin-top: 8px;
    font-size: 14px;
    line-height: 20px;
    font-weight: 400;
    letter-spacing: 0;
    color: var(--muted);
  }
`;

export const Stat = styled.div`
  display: flex;
  flex-direction: column;
  justify-content: space-between;
  padding: 20px;
  background: var(--panel);
  border: 1px solid var(--line);
  border-radius: var(--radius);

  span {
    color: var(--muted);
    font-size: 13px;
  }
  strong {
    font-size: 32px;
    line-height: 36px;
    font-weight: 500;
    letter-spacing: -0.01em;
  }
`;

export const Two = styled.div`
  display: grid;
  grid-template-columns: repeat(auto-fit, minmax(min(100%, 340px), 1fr));
  gap: 16px;
  margin-bottom: 16px;
`;

// Cartões soltos entre os blocos do Painel: 16px de respiro abaixo, como o resto da grade.
export const Block = styled.div`
  margin-bottom: 16px;
`;

// Horários e estados ficam numa linha só, com largura própria; quem encolhe é o texto do lado esquerdo.
export const Fixed = styled.span`
  flex-shrink: 0;
  white-space: nowrap;
  color: var(--muted);
  font-size: 12.5px;
`;

export const Grow = styled.div`
  flex: 1;
  min-width: 0;
  display: flex;
  flex-direction: column;
  gap: 2px;

  a,
  span {
    overflow-wrap: anywhere;
  }
`;
