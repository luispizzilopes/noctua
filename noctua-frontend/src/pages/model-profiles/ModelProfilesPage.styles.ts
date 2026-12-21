import styled from 'styled-components';

export const Content = styled.div``;

export const UsageList = styled.div`
  display: flex;
  flex-direction: column;
  border: 1px solid var(--line);
  border-radius: var(--radius);
  background: var(--panel);
`;

export const UsageRow = styled.div`
  display: grid;
  grid-template-columns: minmax(140px, 1fr) minmax(120px, 2fr) minmax(200px, 2fr);
  align-items: center;
  gap: 16px;
  padding: 14px 16px;

  & + & {
    border-top: 1px solid var(--line);
  }

  .model {
    overflow: hidden;
    text-overflow: ellipsis;
    white-space: nowrap;
    font-family: var(--font-mono);
    font-size: 13px;
  }

  .figures {
    display: flex;
    flex-direction: column;
    gap: 2px;
    font-size: 12px;
    color: var(--muted);
    font-variant-numeric: tabular-nums;
  }

  .figures strong {
    color: var(--text);
    font-size: 14px;
    font-weight: 500;
  }

  @media (max-width: 720px) {
    grid-template-columns: 1fr;
    gap: 8px;
  }
`;

// Barra fina: o quanto do uso total de tokens o modelo respondeu.
export const UsageBar = styled.div`
  height: 6px;
  border-radius: 3px;
  background: var(--panel2);
  overflow: hidden;

  span {
    display: block;
    height: 100%;
    border-radius: 3px;
    background: var(--accent);
  }
`;
