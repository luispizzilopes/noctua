import styled from 'styled-components';

export const Panel = styled.div`
  display: flex;
  flex-direction: column;
  gap: 12px;
  background: var(--warn-bg);
  border: 1px solid var(--warn);
  border-radius: var(--radius);
  padding: 14px 16px;

  strong {
    color: var(--warn);
  }
`;

export const Effects = styled.div`
  display: flex;
  flex-direction: column;
  gap: 8px;
  padding: 10px 12px;
  background: var(--surface, transparent);
  border: 1px solid var(--border);
  border-radius: var(--radius);

  strong {
    color: var(--text);
    font-size: 13px;
  }
`;
