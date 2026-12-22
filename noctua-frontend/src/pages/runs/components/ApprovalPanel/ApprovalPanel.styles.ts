import styled from 'styled-components';

type Tone = 'err' | 'warn' | 'none';

const color = (tone: Tone) => (tone === 'none' ? 'var(--muted)' : `var(--${tone})`);
const bg = (tone: Tone) => (tone === 'none' ? 'var(--info-bg)' : `var(--${tone}-bg)`);

export const Panel = styled.section`
  display: flex;
  flex-direction: column;
  overflow: hidden;
  background: var(--panel);
  border: 1px solid color-mix(in srgb, var(--warn) 45%, var(--line));
  border-radius: var(--radius);
  box-shadow: var(--highlight);
`;

export const Header = styled.header`
  display: flex;
  flex-wrap: wrap;
  align-items: center;
  gap: 12px;
  padding: 14px 18px;
  background: var(--warn-bg);
  border-bottom: 1px solid var(--line);
`;

export const HeaderIcon = styled.span`
  display: grid;
  flex-shrink: 0;
  place-items: center;
  width: 36px;
  height: 36px;
  border-radius: 10px;
  color: var(--warn);
  background: color-mix(in srgb, var(--warn) 16%, transparent);
`;

export const HeaderText = styled.div`
  display: flex;
  flex: 1;
  flex-direction: column;
  gap: 1px;
  min-width: 0;

  strong {
    color: var(--text);
    font-size: 15px;
  }

  span {
    color: var(--muted);
    font-size: 12.5px;
  }
`;

export const DeadlineBadge = styled.span<{ $tone: Tone }>`
  display: inline-flex;
  align-items: center;
  gap: 6px;
  padding: 4px 10px;
  border-radius: 999px;
  font-size: 12.5px;
  font-weight: 600;
  white-space: nowrap;
  color: ${({ $tone }) => color($tone)};
  background: ${({ $tone }) => ($tone === 'none' ? 'var(--info-bg)' : bg($tone))};
  box-shadow: inset 0 0 0 1px color-mix(in srgb, currentColor 22%, transparent);
`;

export const Section = styled.div`
  display: flex;
  flex-direction: column;
  gap: 10px;
  padding: 16px 18px;

  & + & {
    border-top: 1px solid var(--line);
  }
`;

export const SectionTitle = styled.h4`
  margin: 0;
  color: var(--muted);
  font-size: 12.5px;
  font-weight: 600;
`;

// Etapa que terminou → etapa que será liberada; o destino ganha destaque porque é o que o usuário autoriza.
export const Flow = styled.div`
  display: flex;
  flex-wrap: wrap;
  align-items: center;
  gap: 10px;
  color: var(--dim);
`;

export const Step = styled.span<{ $next?: boolean }>`
  display: inline-flex;
  flex-direction: column;
  gap: 1px;
  padding: 7px 12px;
  border-radius: var(--radius-sm);
  background: ${({ $next }) => ($next ? 'var(--accent-bg)' : 'var(--info-bg)')};
  box-shadow: inset 0 0 0 1px
    ${({ $next }) => ($next ? 'color-mix(in srgb, var(--accent) 30%, transparent)' : 'var(--line)')};

  small {
    color: ${({ $next }) => ($next ? 'var(--accent2)' : 'var(--dim)')};
    font-size: 11px;
  }

  b {
    color: var(--text);
    font-size: 13.5px;
    font-weight: 600;
  }
`;

export const Note = styled.p`
  display: flex;
  align-items: flex-start;
  gap: 8px;
  margin: 0;
  color: var(--muted);
  font-size: 13px;
  line-height: 1.5;

  svg {
    flex-shrink: 0;
    margin-top: 2px;
    color: var(--dim);
  }
`;

export const ExtendRow = styled.div`
  display: flex;
  flex-wrap: wrap;
  align-items: center;
  gap: 8px;
`;

export const Dots = styled.span`
  display: inline-flex;
  align-items: center;
  gap: 8px;
  margin-left: auto;
  color: var(--muted);
  font-size: 12.5px;

  i {
    display: inline-flex;
    gap: 4px;
  }

  i > b {
    width: 7px;
    height: 7px;
    border-radius: 50%;
    background: var(--line-strong);
  }

  i > b[data-used='true'] {
    background: var(--warn);
  }
`;

export const Effects = styled.div`
  display: flex;
  flex-direction: column;
  gap: 10px;
`;

export const Permissions = styled.ul`
  display: grid;
  grid-template-columns: repeat(auto-fill, minmax(220px, 1fr));
  gap: 8px;
  margin: 0;
  padding: 0;
  list-style: none;
`;

export const Permission = styled.li<{ $tone: 'ok' | 'warn' | 'err' | 'muted' | 'info' }>`
  display: flex;
  align-items: center;
  gap: 8px;
  padding: 8px 10px;
  border-radius: var(--radius-sm);
  font-size: 13px;
  color: var(--text);
  background: ${({ $tone }) =>
    $tone === 'muted' || $tone === 'info' ? 'var(--info-bg)' : `var(--${$tone}-bg)`};

  svg {
    flex-shrink: 0;
    color: ${({ $tone }) =>
      $tone === 'muted' || $tone === 'info' ? 'var(--muted)' : `var(--${$tone})`};
  }
`;

export const Details = styled.dl`
  display: grid;
  grid-template-columns: auto minmax(0, 1fr);
  gap: 4px 12px;
  margin: 0;
  font-size: 12.5px;

  dt {
    color: var(--dim);
  }

  dd {
    margin: 0;
    color: var(--muted);
    overflow-wrap: anywhere;
  }
`;

export const Footer = styled.footer`
  display: flex;
  flex-wrap: wrap;
  align-items: center;
  gap: 8px;
  padding: 14px 18px;
  background: var(--bg2);
  border-top: 1px solid var(--line);
`;
