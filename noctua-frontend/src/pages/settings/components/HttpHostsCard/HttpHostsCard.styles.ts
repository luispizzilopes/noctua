import styled from 'styled-components';

export const HostRow = styled.div`
  display: flex;
  align-items: center;
  justify-content: space-between;
  gap: 8px;
  padding: 8px 12px;
  background: var(--panel2);
  border: 1px solid var(--line);
  border-radius: var(--radius-sm);

  code {
    overflow-wrap: anywhere;
  }
`;

// Campo de texto e botão de adicionar: o botão fica na base da caixa de texto, com a mesma altura dela. A dica vai fora do campo
// (em Hint), senão ela entra na altura do rótulo e empurra o botão para baixo da caixa.
export const AddRow = styled.div`
  display: flex;
  align-items: flex-end;
  gap: 8px;

  > label {
    flex: 1;
    min-width: 0;
  }
`;

export const Hint = styled.span`
  margin-top: -4px;
  font-size: 12px;
  line-height: 16px;
  color: var(--dim);
`;
