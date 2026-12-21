import styled from 'styled-components';

const rails = {
  err: 'var(--err)',
  warn: 'var(--warn)',
  none: 'transparent',
};

export const Item = styled.article<{ $unread: boolean; $rail: keyof typeof rails }>`
  position: relative;
  display: flex;
  flex-direction: column;
  gap: 6px;
  padding: 12px 14px 12px 18px;
  border-bottom: 1px solid var(--line);
  border-left: 3px solid ${({ $rail }) => rails[$rail]};
  background: ${({ $unread }) => ($unread ? 'var(--accent-bg)' : 'transparent')};
  transition: background var(--fast) var(--ease);

  &:last-child {
    border-bottom: 0;
  }
`;

// Ponto âmbar: só as não lidas têm.
export const UnreadDot = styled.span`
  width: 8px;
  height: 8px;
  flex-shrink: 0;
  border-radius: 50%;
  background: var(--accent);
`;
