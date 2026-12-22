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

// Campo de texto e botão de adicionar: o botão fica na base do campo, com a mesma altura dele.
export const AddRow = styled.div`
  display: flex;
  align-items: flex-end;
  gap: 8px;

  > label {
    flex: 1;
    min-width: 0;
  }
`;
