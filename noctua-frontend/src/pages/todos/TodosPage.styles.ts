import styled from 'styled-components';

export const Panel = styled.div`
  display: flex;
  flex-direction: column;
  gap: 24px;
  min-width: 0;
  /* Linha de tarefa muito comprida cansa a leitura: com a coluna lateral fora, limita a largura. */
  max-width: 880px;
`;

export const AddForm = styled.form`
  display: flex;
  align-items: center;
  gap: 8px;
  padding: 6px 6px 6px 14px;
  background: var(--panel);
  border: 1px solid var(--line-strong);
  border-radius: var(--radius);
  transition:
    border-color var(--fast) var(--ease),
    box-shadow var(--fast) var(--ease);

  &:focus-within {
    border-color: var(--accent);
    box-shadow: 0 0 0 3px var(--accent-bg);
  }
  svg {
    flex-shrink: 0;
    color: var(--dim);
  }
  input {
    flex: 1;
    min-width: 0;
    padding: 8px 0;
    font-size: 15px;
    background: transparent;
    border: 0;
    outline: none;
  }
`;

export const SectionTitle = styled.h4`
  display: flex;
  align-items: center;
  gap: 8px;
  margin: 0;
  font-size: 13px;
  font-weight: 500;
  color: var(--muted);

  span {
    font-weight: 400;
    color: var(--dim);
  }
`;

export const Group = styled.section`
  display: flex;
  flex-direction: column;
  gap: 8px;
`;

export const Items = styled.div`
  display: flex;
  flex-direction: column;
  gap: 8px;
`;

export const Hint = styled.div`
  padding: 28px 16px;
  text-align: center;
  color: var(--muted);
  background: var(--panel);
  border: 1px dashed var(--line-strong);
  border-radius: var(--radius);

  strong {
    display: block;
    margin-bottom: 4px;
    color: var(--text);
  }
`;
