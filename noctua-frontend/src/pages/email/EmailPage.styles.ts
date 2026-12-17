import styled from 'styled-components';

export const Content = styled.div`
  max-width: 900px;
  display: flex;
  flex-direction: column;
  gap: 16px;
`;

// Corpo do modelo e da prévia: o que o usuário digita é código (HTML ou texto com marcadores).
export const Mono = styled.div`
  font-family: var(--font-mono, ui-monospace, monospace);
  font-size: 12.5px;
`;

export const Preview = styled.div`
  border: 1px solid var(--border);
  border-radius: var(--radius, 8px);
  padding: 12px 14px;
  background: var(--surface, transparent);
  max-height: 280px;
  overflow: auto;
  overflow-wrap: anywhere;
  font-size: 13.5px;
`;

export const PlaceholderList = styled.div`
  display: flex;
  flex-wrap: wrap;
  gap: 6px;
`;
