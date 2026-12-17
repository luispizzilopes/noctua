import styled from 'styled-components';

export const TemplateGrid = styled.div`
  display: grid;
  grid-template-columns: repeat(auto-fit, minmax(200px, 1fr));
  gap: 10px;
`;

export const TemplateCard = styled.button<{ $selected: boolean }>`
  display: flex;
  flex-direction: column;
  gap: 4px;
  align-items: flex-start;
  text-align: left;
  background: ${({ $selected }) => ($selected ? 'var(--accent-bg)' : 'var(--panel2)')};
  border: 1px solid ${({ $selected }) => ($selected ? 'var(--accent)' : 'var(--line)')};
  border-radius: var(--radius-sm);
  padding: 12px;
`;
