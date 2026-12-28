import styled from 'styled-components';
import { PHONE } from '../../../../styles/breakpoints';
import { TOUCH } from '../../../../styles/breakpoints';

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

  @media ${PHONE} {
    /* Deixa a próxima coluna aparecendo, para se saber que há mais para o lado. */
    width: min(280px, 82vw);
  }
`;

export const Head = styled.div`
  display: flex;
  align-items: center;
  gap: 4px;

  h3 {
    margin: 0;
    font-size: 13px;
    flex: 1;
    min-width: 0;
    overflow: hidden;
    text-overflow: ellipsis;
    white-space: nowrap;
  }
`;

// Ações da coluna: ícones discretos que só ganham fundo ao passar o mouse, para o nome da coluna não quebrar.
export const IconButton = styled.button<{ $danger?: boolean }>`
  display: grid;
  place-items: center;
  flex-shrink: 0;
  width: 24px;
  height: 24px;
  color: var(--dim);
  background: transparent;
  border: 0;
  border-radius: 6px;
  transition:
    color var(--fast) var(--ease),
    background-color var(--fast) var(--ease);

  &:hover:not(:disabled) {
    color: ${({ $danger }) => ($danger ? 'var(--err)' : 'var(--text)')};
    background: ${({ $danger }) => ($danger ? 'var(--err-bg)' : 'var(--panel2)')};
  }
  &:disabled {
    opacity: 0.3;
  }

  @media ${TOUCH} {
    width: 32px;
    height: 32px;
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
