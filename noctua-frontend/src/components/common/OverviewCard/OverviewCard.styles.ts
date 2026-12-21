import styled from 'styled-components';

export const Grid = styled.div`
  display: grid;
  grid-template-columns: repeat(auto-fill, minmax(min(100%, 340px), 1fr));
  gap: 16px;
`;

export const Arrow = styled.span`
  display: grid;
  place-items: center;
  width: 28px;
  height: 28px;
  flex-shrink: 0;
  margin-left: auto;
  border-radius: 50%;
  color: var(--dim);
  transition:
    color var(--fast) var(--ease),
    background-color var(--fast) var(--ease),
    transform var(--fast) var(--ease);
`;

export const Box = styled.article`
  display: flex;
  flex-direction: column;
  gap: 16px;
  padding: 20px;
  border: 1px solid var(--line);
  border-radius: var(--radius);
  background: var(--panel);
  cursor: pointer;
  transition:
    border-color var(--fast) var(--ease),
    background-color var(--fast) var(--ease);

  &:hover,
  &:focus-within {
    border-color: var(--line-strong);
    background: color-mix(in srgb, var(--panel) 70%, var(--panel2));
  }

  &:hover ${Arrow}, &:focus-within ${Arrow} {
    color: var(--on-accent);
    background: var(--accent);
    transform: translateX(2px);
  }
`;

export const Head = styled.div`
  display: flex;
  align-items: center;
  gap: 14px;

  > div:not(:first-child):not(:last-child),
  > div:first-child:not(:only-child) {
    min-width: 0;
  }

  h3 {
    margin: 0;
    overflow: hidden;
    text-overflow: ellipsis;
    white-space: nowrap;
    font-size: 16px;
    line-height: 24px;
    font-weight: 500;
  }

  h3 button {
    max-width: 100%;
    padding: 0;
    border: 0;
    background: none;
    color: inherit;
    font: inherit;
    cursor: pointer;
  }

  h3 button:focus-visible {
    outline: 2px solid var(--accent);
    outline-offset: 3px;
    border-radius: 2px;
  }

  p {
    margin: 2px 0 0;
    color: var(--muted);
    font-size: 13px;
  }
`;

export const Body = styled.div`
  min-width: 0;
`;

export const Foot = styled.small`
  margin-top: auto;
  color: var(--dim);
  font-size: 12px;
`;

export const Create = styled.button`
  display: flex;
  align-items: center;
  justify-content: center;
  gap: 8px;
  min-height: 160px;
  border: 1px dashed var(--line-strong);
  border-radius: var(--radius);
  background: transparent;
  color: var(--muted);
  font-size: 14px;
  cursor: pointer;
  transition:
    color var(--fast) var(--ease),
    border-color var(--fast) var(--ease),
    background-color var(--fast) var(--ease);

  &:hover {
    color: var(--text);
    border-color: var(--accent);
    background: var(--accent-bg);
  }
`;
