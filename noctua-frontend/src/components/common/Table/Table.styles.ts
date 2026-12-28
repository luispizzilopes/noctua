import styled from 'styled-components';
import { PHONE } from '../../../styles/breakpoints';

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

  /* Com stack, no telefone cada linha vira um cartão e o data-label de cada célula substitui o cabeçalho. */
  @media ${PHONE} {
    &[data-stack] {
      display: block;

      thead,
      tbody,
      tr,
      td {
        display: block;
      }
      th {
        display: none;
      }
      th[data-select-all] {
        display: flex;
        align-items: center;
        gap: 10px;
        padding: 8px 0 12px;
      }
      th[data-select-all]::after {
        content: 'Selecionar todas';
      }
      tbody tr {
        position: relative;
        padding: 12px 0;
        border-bottom: 1px solid var(--line);
      }
      tbody tr:last-child {
        border-bottom: 0;
      }
      tbody td {
        padding: 3px 0;
        border: 0;
        overflow-wrap: anywhere;
      }
      tbody tr:hover td {
        background: transparent;
      }
      td[data-label]::before {
        content: attr(data-label) ': ';
        color: var(--dim);
        font-size: 12px;
      }
      tr[data-selectable] {
        padding-left: 30px;
      }
      td[data-select] {
        position: absolute;
        top: 12px;
        left: 0;
      }
      td[data-actions] {
        padding-top: 10px;
      }
      td[data-actions] > div {
        flex-wrap: wrap;
      }
    }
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
