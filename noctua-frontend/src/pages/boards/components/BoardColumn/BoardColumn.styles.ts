import styled from 'styled-components';

export const Column = styled.section<{ $over: boolean }>`
  width: 280px;
  flex-shrink: 0;
  display: flex;
  flex-direction: column;
  gap: 8px;
  background: ${({ $over }) => ($over ? 'var(--accent-bg)' : 'var(--bg2)')};
  border: 1px solid var(--line);
  border-radius: var(--radius);
  padding: 10px;
`;

export const Head = styled.div`
  display: flex;
  align-items: center;
  gap: 6px;

  h3 {
    margin: 0;
    font-size: 13px;
    flex: 1;
  }
`;

export const Cards = styled.div`
  display: flex;
  flex-direction: column;
  gap: 8px;
  min-height: 40px;
`;

export const AddRow = styled.form`
  display: flex;
  gap: 6px;

  input {
    flex: 1;
    min-width: 0;
    background: var(--panel);
    border: 1px solid var(--line);
    border-radius: var(--radius-sm);
    padding: 6px 8px;
  }
`;
