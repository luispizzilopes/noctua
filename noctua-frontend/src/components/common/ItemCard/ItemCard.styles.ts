import styled, { css } from 'styled-components';

export const CardGrid = styled.div`
  display: grid;
  grid-template-columns: repeat(auto-fill, minmax(min(100%, 300px), 1fr));
  gap: 12px;
`;

export const Box = styled.article<{ $highlight: boolean; $alert: boolean; $clickable?: boolean }>`
  display: flex;
  flex-direction: column;
  gap: 12px;
  padding: 16px;
  border: 1px solid var(--line);
  border-radius: var(--radius);
  background: var(--panel);
  transition: border-color var(--fast) var(--ease);
  ${({ $clickable }) => $clickable && 'cursor: pointer;'}

  ${({ $highlight }) =>
    $highlight &&
    css`
      border-color: color-mix(in srgb, var(--accent) 45%, transparent);
      box-shadow: inset 0 2px 0 var(--accent);
    `}

  ${({ $alert }) =>
    $alert &&
    css`
      border-color: color-mix(in srgb, var(--err) 45%, transparent);
    `}

  &:hover,
  &:focus-within {
    border-color: var(--line-strong);
  }

  small {
    color: var(--muted);
    font-size: 12.5px;
    line-height: 1.5;
  }
`;

export const Head = styled.div`
  display: flex;
  align-items: center;
  gap: 12px;
`;

export const IconTile = styled.div<{ $highlight: boolean }>`
  display: grid;
  place-items: center;
  flex-shrink: 0;
  width: 40px;
  height: 40px;
  border-radius: 10px;
  border: 1px solid var(--line);
  background: var(--panel2);
  color: var(--muted);

  ${({ $highlight }) =>
    $highlight &&
    css`
      color: var(--accent2);
      background: var(--accent-bg);
      border-color: color-mix(in srgb, var(--accent) 35%, transparent);
    `}
`;

export const Titles = styled.div<{ $mono: boolean }>`
  flex: 1;
  min-width: 0;

  h4 {
    margin: 0;
    overflow: hidden;
    text-overflow: ellipsis;
    white-space: nowrap;
    font-size: 14px;
    font-weight: 500;
    ${({ $mono }) => $mono && 'font-family: var(--font-mono); font-size: 13px;'}
  }

  p {
    margin: 2px 0 0;
    overflow: hidden;
    text-overflow: ellipsis;
    white-space: nowrap;
    color: var(--muted);
    font-family: var(--font-mono);
    font-size: 12px;
  }
`;

export const Badges = styled.div`
  display: flex;
  flex-wrap: wrap;
  align-items: center;
  gap: 8px 12px;
`;

export const Facts = styled.dl`
  display: grid;
  grid-template-columns: repeat(2, minmax(0, 1fr));
  gap: 8px 16px;
  margin: 0;
  padding-top: 12px;
  border-top: 1px solid var(--line);

  dt {
    color: var(--dim);
    font-size: 11.5px;
  }

  dd {
    margin: 2px 0 0;
    overflow: hidden;
    text-overflow: ellipsis;
    white-space: nowrap;
    font-size: 13px;
  }
`;

// Em telas com mouse as ações ficam discretas até o cartão ser tocado; no toque aparecem sempre.
export const Actions = styled.div`
  display: flex;
  flex-wrap: wrap;
  justify-content: flex-end;
  gap: 6px;
  margin-top: auto;

  @media (hover: hover) {
    opacity: 0.55;
    transition: opacity var(--fast) var(--ease);

    ${Box}:hover &,
    ${Box}:focus-within & {
      opacity: 1;
    }
  }
`;

// O nome como botão sem aparência de botão: dá foco e Enter ao cartão clicável.
export const OpenButton = styled.button`
  max-width: 100%;
  overflow: hidden;
  padding: 0;
  border: 0;
  background: none;
  color: inherit;
  font: inherit;
  text-align: left;
  text-overflow: ellipsis;
  white-space: nowrap;
  cursor: pointer;

  &:focus-visible {
    outline: 2px solid var(--accent);
    outline-offset: 2px;
    border-radius: 2px;
  }
`;
