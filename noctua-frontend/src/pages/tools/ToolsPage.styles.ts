import styled, { css } from 'styled-components';

export const Summary = styled.div<{ $ok: boolean }>`
  display: flex;
  flex-wrap: wrap;
  align-items: center;
  gap: 16px 24px;
  padding: 16px 20px;
  border: 1px solid
    ${({ $ok }) => ($ok ? 'color-mix(in srgb, var(--ok) 35%, transparent)' : 'color-mix(in srgb, var(--err) 40%, transparent)')};
  border-radius: var(--radius);
  background: ${({ $ok }) => ($ok ? 'var(--ok-bg)' : 'var(--err-bg)')};
`;

export const SummaryText = styled.div`
  flex: 1 1 280px;
  min-width: 0;

  strong {
    display: block;
    font-weight: 600;
  }

  span {
    color: var(--muted);
    font-size: 13px;
  }
`;

export const Counter = styled.div`
  flex: 0 1 220px;
  display: flex;
  flex-direction: column;
  gap: 6px;
  font-size: 12px;
  color: var(--muted);
`;

export const HowTo = styled.ol`
  display: flex;
  flex-wrap: wrap;
  gap: 8px 24px;
  margin: 0;
  padding: 0;
  list-style: none;
  counter-reset: step;
  color: var(--muted);
  font-size: 13px;

  li {
    display: flex;
    align-items: center;
    gap: 8px;
    counter-increment: step;
  }

  li::before {
    content: counter(step);
    display: grid;
    place-items: center;
    width: 20px;
    height: 20px;
    border-radius: 50%;
    border: 1px solid var(--line-strong);
    color: var(--text);
    font-size: 11px;
  }
`;

export const Toolbar = styled.div`
  display: flex;
  flex-wrap: wrap;
  align-items: center;
  justify-content: space-between;
  gap: 12px;
`;

export const Search = styled.label`
  display: flex;
  align-items: center;
  gap: 8px;
  height: 34px;
  padding: 0 10px;
  min-width: min(100%, 240px);
  border: 1px solid var(--line);
  border-radius: var(--radius-sm);
  background: var(--panel);
  color: var(--muted);

  &:focus-within {
    border-color: var(--accent);
  }

  input {
    flex: 1;
    min-width: 0;
    border: 0;
    outline: 0;
    background: transparent;
    color: var(--text);
    font: inherit;
    font-size: 13px;
  }
`;

export const SectionTitle = styled.h3`
  display: flex;
  align-items: baseline;
  gap: 8px;
  margin: 8px 0 0;
  font-size: 14px;
  font-weight: 500;

  small {
    color: var(--muted);
    font-size: 12px;
    font-weight: 400;
  }
`;

export const Grid = styled.div`
  display: grid;
  grid-template-columns: repeat(auto-fill, minmax(min(100%, 300px), 1fr));
  gap: 12px;
`;

export const ToolCard = styled.article<{ $missing: boolean; $alert: boolean }>`
  display: flex;
  flex-direction: column;
  gap: 12px;
  padding: 16px;
  border: 1px solid
    ${({ $alert }) => ($alert ? 'color-mix(in srgb, var(--err) 45%, transparent)' : 'var(--line)')};
  border-radius: var(--radius);
  background: var(--panel);
  transition:
    border-color var(--fast) var(--ease),
    transform var(--fast) var(--ease);

  ${({ $missing }) =>
    !$missing &&
    css`
      &:hover {
        border-color: var(--line-strong);
        transform: translateY(-1px);
      }
    `}
`;

export const CardHead = styled.div`
  display: flex;
  align-items: center;
  gap: 12px;
`;

export const Titles = styled.div`
  flex: 1;
  min-width: 0;

  h4 {
    margin: 0;
    font-size: 14px;
    font-weight: 600;
  }

  p {
    margin: 2px 0 0;
    color: var(--muted);
    font-size: 12px;
    line-height: 1.4;
  }
`;

export const IconTile = styled.div<{ $color: string | null; $muted?: boolean }>`
  display: grid;
  place-items: center;
  flex-shrink: 0;
  width: 44px;
  height: 44px;
  border-radius: 12px;
  color: ${({ $color }) => $color ?? 'var(--text)'};
  background: ${({ $color }) => ($color ? `color-mix(in srgb, ${$color} 14%, transparent)` : 'var(--panel2)')};
  border: 1px solid
    ${({ $color }) => ($color ? `color-mix(in srgb, ${$color} 28%, transparent)` : 'var(--line)')};
  ${({ $muted }) =>
    $muted &&
    css`
      filter: grayscale(1);
      opacity: 0.45;
    `}
`;

export const Commands = styled.div`
  display: flex;
  flex-wrap: wrap;
  gap: 6px;
`;

export const CommandButton = styled.button<{ $copied: boolean }>`
  display: inline-flex;
  align-items: center;
  gap: 6px;
  height: 26px;
  padding: 0 8px;
  border: 1px solid
    ${({ $copied }) => ($copied ? 'color-mix(in srgb, var(--ok) 50%, transparent)' : 'var(--line)')};
  border-radius: var(--radius-sm);
  background: ${({ $copied }) => ($copied ? 'var(--ok-bg)' : 'transparent')};
  color: ${({ $copied }) => ($copied ? 'var(--ok)' : 'var(--text)')};
  font-family: var(--font-mono);
  font-size: 12px;
  cursor: pointer;
  transition:
    border-color var(--fast) var(--ease),
    background var(--fast) var(--ease);

  svg {
    opacity: 0.55;
  }

  &:hover {
    border-color: var(--line-strong);
    background: var(--panel2);
  }
`;

export const MissingNote = styled.p`
  margin: 0;
  color: var(--dim);
  font-size: 12px;
`;
