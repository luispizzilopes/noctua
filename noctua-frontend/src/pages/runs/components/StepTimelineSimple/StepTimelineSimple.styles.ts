import styled, { css, keyframes } from 'styled-components';

export const Wrap = styled.div`
  display: flex;
  flex-direction: column;
  gap: 20px;
`;

export const Stats = styled.div`
  display: flex;
  align-items: center;
  flex-wrap: wrap;
  gap: 8px 24px;
  padding: 14px 16px;
  background: var(--panel);
  border: 1px solid var(--line);
  border-radius: var(--radius);
`;

export const Stat = styled.div`
  display: flex;
  flex-direction: column;
  gap: 2px;

  span {
    font-size: 12px;
    color: var(--muted);
  }
  strong {
    font-size: 15px;
    font-weight: 500;
  }
`;

export const Outcome = styled.div`
  display: flex;
  align-items: center;
  flex-wrap: wrap;
  gap: 6px;
`;

export const Spread = styled.span`
  margin-left: auto;
`;

export const List = styled.ol`
  list-style: none;
  margin: 0;
  padding: 0;
`;

export const Step = styled.li`
  position: relative;
  display: grid;
  grid-template-columns: 32px minmax(0, 1fr);
  gap: 14px;
  padding-bottom: 12px;

  /* Linha que liga uma etapa à próxima. */
  &:not(:last-child)::before {
    content: '';
    position: absolute;
    left: 15px;
    top: 36px;
    bottom: -2px;
    width: 2px;
    background: var(--line);
  }
`;

const pulse = keyframes`
  0% { box-shadow: 0 0 0 0 color-mix(in srgb, var(--info) 40%, transparent); }
  100% { box-shadow: 0 0 0 10px transparent; }
`;

const spin = keyframes`
  to {
    transform: rotate(360deg);
  }
`;

export const Node = styled.span<{ $tone: string; $running: boolean }>`
  display: grid;
  place-items: center;
  width: 32px;
  height: 32px;
  color: var(--${({ $tone }) => $tone});
  background: var(--panel);
  border: 1px solid color-mix(in srgb, var(--${({ $tone }) => $tone}) 40%, var(--line));
  border-radius: 50%;
  ${({ $running }) =>
    $running &&
    css`
      animation: ${pulse} 1.6s var(--ease) infinite;
    `}

  .spin {
    animation: ${spin} 900ms linear infinite;
  }
`;

export const Card = styled.div<{ $failed: boolean }>`
  min-width: 0;
  background: ${({ $failed }) => ($failed ? 'var(--err-bg)' : 'var(--panel)')};
  border: 1px solid
    ${({ $failed }) => ($failed ? 'color-mix(in srgb, var(--err) 35%, transparent)' : 'var(--line)')};
  border-radius: 12px;
  transition: border-color var(--fast) var(--ease);

  &:hover {
    border-color: ${({ $failed }) =>
      $failed ? 'color-mix(in srgb, var(--err) 55%, transparent)' : 'var(--line-strong)'};
  }
`;

export const Head = styled.button`
  display: flex;
  flex-direction: column;
  gap: 6px;
  width: 100%;
  padding: 12px 14px;
  text-align: left;
  color: inherit;
  background: none;
  border: 0;
  border-radius: 12px;
`;

export const Line = styled.span`
  display: flex;
  align-items: center;
  gap: 8px;
  min-width: 0;

  strong {
    min-width: 0;
    overflow: hidden;
    text-overflow: ellipsis;
    white-space: nowrap;
    font-weight: 500;
  }
  svg {
    flex-shrink: 0;
    color: var(--dim);
  }
`;

export const Tag = styled.span`
  flex-shrink: 0;
  padding: 0 6px;
  font-size: 11.5px;
  line-height: 18px;
  color: var(--muted);
  background: var(--bg2);
  border: 1px solid var(--line);
  border-radius: 5px;
`;

export const Time = styled.span`
  margin-left: auto;
  flex-shrink: 0;
  font-size: 12.5px;
  color: var(--muted);
`;

export const Summary = styled.span<{ $muted: boolean; $error: boolean }>`
  display: -webkit-box;
  -webkit-line-clamp: 2;
  -webkit-box-orient: vertical;
  overflow: hidden;
  font-size: 13px;
  line-height: 19px;
  overflow-wrap: anywhere;
  color: ${({ $error, $muted }) => ($error ? 'var(--err)' : $muted ? 'var(--dim)' : 'var(--muted)')};
`;

export const Bar = styled.span`
  display: block;
  height: 3px;
  overflow: hidden;
  background: var(--line);
  border-radius: 999px;

  i {
    display: block;
    height: 100%;
    border-radius: inherit;
  }
`;

export const Fill = styled.i<{ $percent: number; $tone: string }>`
  width: ${({ $percent }) => $percent}%;
  background: var(--${({ $tone }) => $tone});
  opacity: 0.8;
`;

export const Detail = styled.div`
  display: flex;
  flex-direction: column;
  gap: 8px;
  padding: 0 14px 14px;

  a {
    overflow-wrap: anywhere;
  }
`;

export const Facts = styled.div`
  display: flex;
  flex-wrap: wrap;
  gap: 6px;
`;
