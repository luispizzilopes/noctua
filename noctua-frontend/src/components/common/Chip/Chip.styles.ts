import styled, { css } from 'styled-components';

export type Tone = 'ok' | 'err' | 'warn' | 'info' | 'muted' | 'accent' | 'violet';

// Chips são texto quieto com hairline. Só estados que significam algo (ok, erro, atenção) ganham cor.
const tones: Record<Tone, ReturnType<typeof css>> = {
  ok: css`
    color: var(--ok);
    border-color: color-mix(in srgb, var(--ok) 30%, transparent);
  `,
  err: css`
    color: var(--err);
    border-color: color-mix(in srgb, var(--err) 35%, transparent);
  `,
  warn: css`
    color: var(--warn);
    border-color: color-mix(in srgb, var(--warn) 30%, transparent);
  `,
  accent: css`
    color: var(--accent2);
    border-color: color-mix(in srgb, var(--accent) 35%, transparent);
  `,
  info: css`
    color: var(--muted);
  `,
  muted: css`
    color: var(--muted);
  `,
  violet: css`
    color: var(--muted);
  `,
};

export const StyledChip = styled.span<{ $tone: Tone }>`
  display: inline-flex;
  flex-shrink: 0;
  align-items: center;
  gap: 6px;
  height: 22px;
  padding: 0 8px;
  font-size: 12px;
  line-height: 16px;
  white-space: nowrap;
  border: 1px solid var(--line);
  border-radius: 6px;
  background: transparent;
  ${({ $tone }) => tones[$tone]}
`;

export const Dot = styled.span`
  width: 6px;
  height: 6px;
  border-radius: 50%;
  background: currentColor;
`;
