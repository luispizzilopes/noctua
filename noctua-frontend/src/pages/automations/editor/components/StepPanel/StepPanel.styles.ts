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

// Mesma grade de colunas do FormGrid dos seletores acima: o primeiro espaço vazio ocupa a coluna do "Perfil de modelo" e o botão
// fica na do "Espaço de trabalho", com a largura do dropdown. Em uma coluna só, o espaço vazio não tem altura e some.
// O recuo negativo cancela o respiro de baixo do campo (12px) e o espaçamento entre blocos (14px), deixando ~6px.
export const WorkspaceAction = styled.div`
  display: grid;
  grid-template-columns: repeat(auto-fit, minmax(min(100%, 200px), 1fr));
  column-gap: 12px;
  margin-top: -20px;

  > button {
    width: 100%;
    justify-content: center;
  }
`;

// Campo de texto e botão de adicionar: o botão fica na base do campo (e não centralizado no rótulo + campo) e tem a mesma
// altura dele; o campo ocupa o que sobrar da linha.
export const AddRow = styled.div`
  display: flex;
  align-items: flex-end;
  gap: 8px;

  > label {
    flex: 1;
    min-width: 0;
  }

  > button {
    flex: none;
    width: 36px;
    padding: 0;
    justify-content: center;
  }
`;

export const ItemRow = styled.div`
  display: flex;
  align-items: center;
  justify-content: space-between;
  gap: 8px;
  min-width: 0;

  code {
    overflow-wrap: anywhere;
  }
`;

// "@campo": o mesmo visual onde quer que um campo de retorno apareça (instrução, chips e aba Retorno), para o olho ligar os dois.
export const MentionChip = styled.span<{ $used?: boolean }>`
  display: inline-flex;
  align-items: center;
  gap: 4px;
  padding: 1px 8px;
  border-radius: 999px;
  font-family: var(--font-mono);
  font-size: 12px;
  line-height: 18px;
  color: ${({ $used = true }) => ($used ? 'var(--accent2)' : 'var(--muted)')};
  background: ${({ $used = true }) => ($used ? 'var(--accent-bg)' : 'transparent')};
  border: 1px solid
    ${({ $used = true }) => ($used ? 'color-mix(in srgb, var(--accent) 35%, transparent)' : 'var(--line-strong)')};
`;
