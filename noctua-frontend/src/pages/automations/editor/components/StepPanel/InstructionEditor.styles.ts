import styled, { css } from 'styled-components';
import { TOUCH } from '../../../../../styles/breakpoints';

// O texto e o destaque precisam ocupar exatamente o mesmo espaço (mesma fonte, mesmas margens e quebras), senão as marcas
// deslizam em relação às letras.
const text = css`
  box-sizing: border-box;
  width: 100%;
  margin: 0;
  padding: 10px 12px;
  border: 0;
  font-family: var(--font-mono);
  font-size: 12.5px;
  line-height: 20px;
  letter-spacing: normal;
  white-space: pre-wrap;
  overflow-wrap: break-word;
  word-break: normal;
  tab-size: 2;

  @media ${TOUCH} {
    font-size: 16px;
    line-height: 24px;
  }
`;

export const Frame = styled.div<{ $focused: boolean }>`
  position: relative;
  background: var(--panel2);
  border: 1px solid ${({ $focused }) => ($focused ? 'var(--accent)' : 'var(--line)')};
  border-radius: 8px;
  transition: border-color var(--fast) var(--ease);
`;

export const Backdrop = styled.div`
  ${text}
  position: absolute;
  inset: 0;
  overflow: hidden;
  pointer-events: none;
  color: transparent;
`;

export const Area = styled.textarea`
  ${text}
  position: relative;
  display: block;
  min-height: 220px;
  resize: none;
  overflow: hidden;
  background: transparent;
  color: var(--text);

  &:focus {
    outline: none;
  }
`;

// Medidor invisível do ponto onde o cursor está, para abrir o menu ao lado dele.
export const Mirror = styled.div`
  ${text}
  position: absolute;
  inset: 0;
  visibility: hidden;
  pointer-events: none;
  overflow: hidden;
`;

export const Mark = styled.mark<{ $kind: 'field' | 'unknown' | 'reference' }>`
  color: transparent;
  border-radius: 4px;
  ${({ $kind }) =>
    $kind === 'field'
      ? css`
          background: var(--accent-bg);
          box-shadow: 0 0 0 1px color-mix(in srgb, var(--accent) 40%, transparent);
        `
      : $kind === 'unknown'
        ? css`
            background: var(--warn-bg);
            box-shadow: 0 0 0 1px color-mix(in srgb, var(--warn) 55%, transparent);
          `
        : css`
            background: var(--info-bg);
          `}
`;

export const Menu = styled.ul`
  position: absolute;
  z-index: 20;
  width: min(320px, calc(100% - 8px));
  max-height: 232px;
  overflow: auto;
  margin: 0;
  padding: 4px;
  list-style: none;
  background: var(--panel);
  border: 1px solid var(--line-strong);
  border-radius: var(--radius-sm);
  box-shadow: var(--shadow);
`;

export const MenuItem = styled.li<{ $active: boolean }>`
  display: flex;
  flex-direction: column;
  gap: 1px;
  padding: 6px 8px;
  border-radius: 6px;
  cursor: pointer;
  background: ${({ $active }) => ($active ? 'var(--panel2)' : 'transparent')};

  strong {
    font-family: var(--font-mono);
    font-size: 12.5px;
    font-weight: 500;
    overflow-wrap: anywhere;
  }

  span {
    font-size: 11.5px;
    color: var(--muted);
  }
`;

export const MenuHint = styled.li`
  padding: 6px 8px;
  font-size: 12px;
  color: var(--muted);
`;

export const Chips = styled.div`
  display: flex;
  flex-wrap: wrap;
  align-items: center;
  gap: 6px;
`;

export const ChipButton = styled.button`
  background: none;
  border: 0;
  padding: 0;
  cursor: pointer;
  border-radius: 999px;

  &:focus-visible {
    outline: 2px solid var(--accent);
    outline-offset: 2px;
  }
`;

export const Suggestion = styled.div`
  display: flex;
  align-items: center;
  gap: 10px;
  flex-wrap: wrap;
  padding: 8px 12px;
  background: var(--warn-bg);
  border-left: 2px solid var(--warn);
  border-radius: 0 var(--radius-sm) var(--radius-sm) 0;
  font-size: 12.5px;

  > span {
    flex: 1 1 200px;
  }
`;

export const Groups = styled.div`
  display: flex;
  flex-direction: column;
  gap: 10px;
`;
