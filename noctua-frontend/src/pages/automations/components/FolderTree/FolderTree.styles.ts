import styled, { css } from 'styled-components';
import { TOUCH } from '../../../../styles/breakpoints';

export const Panel = styled.nav`
  display: flex;
  flex-direction: column;
  gap: 2px;
  padding: 8px;
  background: var(--panel);
  border: 1px solid var(--line);
  border-radius: var(--radius);
  align-self: start;
  min-width: 0;
`;

export const PanelHeader = styled.div`
  display: flex;
  align-items: center;
  justify-content: space-between;
  padding: 4px 6px 8px;
  font-size: 12px;
  color: var(--dim);
`;

const dropState = css<{ $drop: 'ok' | 'no' | null }>`
  ${({ $drop }) =>
    $drop === 'ok' &&
    css`
      background: var(--accent-bg);
      outline: 1px solid var(--accent);
    `}
  ${({ $drop }) =>
    $drop === 'no' &&
    css`
      outline: 1px dashed var(--err);
      cursor: not-allowed;
    `}
`;

export const NodeRow = styled.div<{ $active: boolean; $drop: 'ok' | 'no' | null; $depth: number }>`
  display: flex;
  align-items: center;
  gap: 4px;
  padding: 0 4px 0 ${({ $depth }) => 4 + $depth * 14}px;
  border-radius: 6px;
  background: ${({ $active }) => ($active ? 'var(--panel2)' : 'transparent')};
  ${dropState}

  &:hover {
    background: var(--panel2);
  }

  .actions {
    display: none;
    gap: 2px;
  }
  &:hover .actions,
  &:focus-within .actions {
    display: inline-flex;
  }

  /* Sem mouse não existe hover: as ações ficam sempre à mostra. */
  @media (hover: none) {
    .actions {
      display: inline-flex;
    }
  }
`;

export const NodeButton = styled.button<{ $active: boolean }>`
  flex: 1;
  min-width: 0;
  display: flex;
  align-items: center;
  gap: 6px;
  height: 32px;
  padding: 0 4px;
  background: none;
  border: 0;
  color: ${({ $active }) => ($active ? 'var(--text)' : 'var(--muted)')};
  font-weight: ${({ $active }) => ($active ? 500 : 400)};
  text-align: left;
  font-size: 13px;

  span.name {
    flex: 1;
    min-width: 0;
    overflow: hidden;
    text-overflow: ellipsis;
    white-space: nowrap;
  }

  small {
    color: var(--dim);
    font-size: 12px;
  }
`;

export const IconButton = styled.button`
  display: grid;
  place-items: center;
  width: 24px;
  height: 24px;
  background: none;
  border: 0;
  border-radius: 6px;
  color: var(--dim);

  &:hover {
    color: var(--text);
    background: var(--line);
  }

  @media ${TOUCH} {
    width: 32px;
    height: 32px;
  }
`;

export const Hint = styled.p`
  margin: 4px 6px 0;
  font-size: 12px;
  color: var(--dim);
`;
