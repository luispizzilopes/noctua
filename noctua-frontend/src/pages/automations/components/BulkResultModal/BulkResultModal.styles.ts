import styled from 'styled-components';

export const List = styled.ul`
  list-style: none;
  margin: 12px 0 0;
  padding: 0;
  max-height: 320px;
  overflow-y: auto;
`;

export const Item = styled.li`
  display: grid;
  grid-template-columns: auto 1fr;
  gap: 4px 12px;
  align-items: start;
  padding: 8px 0;
  border-bottom: 1px solid var(--line);
  font-size: 13px;

  &:last-child {
    border-bottom: 0;
  }

  p {
    grid-column: 2;
    margin: 0;
    color: var(--muted);
  }
`;
