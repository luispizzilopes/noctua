import styled from 'styled-components';

export const Scroll = styled.div`
  overflow-x: auto;
`;

export const Table = styled.table`
  width: 100%;
  border-collapse: collapse;

  th {
    color: var(--dim);
    font-weight: 400;
    font-size: 12px;
    line-height: 16px;
    text-align: left;
    padding: 8px 12px;
    border-bottom: 1px solid var(--line);
    white-space: nowrap;
  }

  td {
    padding: 12px;
    border-bottom: 1px solid var(--line);
    vertical-align: middle;
  }

  tbody tr:last-child td {
    border-bottom: 0;
  }
`;

export const ClickableRow = styled.tr`
  cursor: pointer;

  td {
    transition: background-color var(--fast) var(--ease);
  }
  &:hover td {
    background: var(--panel2);
  }
  &:hover td:first-child {
    border-top-left-radius: 8px;
    border-bottom-left-radius: 8px;
  }
  &:hover td:last-child {
    border-top-right-radius: 8px;
    border-bottom-right-radius: 8px;
  }
`;
