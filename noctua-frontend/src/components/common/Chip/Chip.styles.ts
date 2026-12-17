import styled, { css } from 'styled-components';

export type Tone = 'ok' | 'err' | 'warn' | 'info' | 'muted' | 'accent' | 'violet';

const tones: Record<Tone, ReturnType<typeof css>> = {
  ok: css`
    background: var(--ok-bg);
    color: var(--ok);
  `,
  err: css`
    background: var(--err-bg);
    color: var(--err);
  `,
  warn: css`
    background: var(--warn-bg);
    color: var(--warn);
  `,
  info: css`
    background: var(--info-bg);
    color: var(--info);
  `,
  muted: css`
    background: var(--panel2);
    color: var(--muted);
  `,
  accent: css`
    background: var(--accent-bg);
    color: var(--accent2);
  `,
  violet: css`
    background: var(--violet-bg);
    color: var(--violet);
  `,
};

export const StyledChip = styled.span<{ $tone: Tone }>`
  display: inline-flex;
  align-items: center;
  gap: 5px;
  font-size: 11.5px;
  font-weight: 500;
  padding: 2px 8px;
  border-radius: 20px;
  white-space: nowrap;
  ${({ $tone }) => tones[$tone]}
`;

export const Dot = styled.span`
  width: 6px;
  height: 6px;
  border-radius: 50%;
  background: currentColor;
`;
