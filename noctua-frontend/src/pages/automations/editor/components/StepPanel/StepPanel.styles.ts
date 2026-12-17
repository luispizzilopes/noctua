import styled from 'styled-components';

// Cada campo de retorno é um bloco próprio: o conteúdo quebra pela largura do painel, não por breakpoint da tela.
export const FieldCard = styled.div`
  display: flex;
  flex-direction: column;
  gap: 12px;
  padding: 12px;
  background: var(--panel2);
  border: 1px solid var(--line);
  border-radius: 10px;
`;

export const FieldHead = styled.div`
  display: flex;
  align-items: center;
  justify-content: space-between;
  gap: 8px;
  color: var(--muted);
  font-size: 12px;
`;

export const FieldGrid = styled.div`
  display: grid;
  grid-template-columns: repeat(auto-fit, minmax(min(100%, 140px), 1fr));
  gap: 12px;
`;

export const FieldWide = styled.div`
  grid-column: 1 / -1;
`;

export const DangerBox = styled.div`
  display: flex;
  flex-direction: column;
  gap: 8px;
  background: var(--err-bg);
  border: 1px solid var(--err);
  border-radius: var(--radius-sm);
  padding: 12px;
  font-size: 13px;

  strong {
    color: var(--err);
  }
`;

export const PanelBox = styled.div`
  display: flex;
  flex-direction: column;
  gap: 14px;
`;

export const Body = styled.div`
  display: flex;
  flex-direction: column;
  gap: 14px;
  padding-top: 14px;
`;
