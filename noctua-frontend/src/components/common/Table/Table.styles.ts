import styled from 'styled-components';

export const Scroll = styled.div`
  overflow-x: auto;
`;

export const Table = styled.table`
  width: 100%;
  border-collapse: collapse;

  th {
    color: var(--muted);
    font-weight: 500;
    font-size: 12px;
    text-align: left;
    padding: 8px 10px;
    border-bottom: 1px solid var(--line);
    white-space: nowrap;
  }

  td {
    padding: 10px;
    border-bottom: 1px solid var(--line);
    vertical-align: middle;
  }
`;

export const ClickableRow = styled.tr`
  cursor: pointer;

  &:hover td {
    background: var(--panel2);
  }
`;
