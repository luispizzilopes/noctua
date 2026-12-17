import styled from 'styled-components';

export const Item = styled.article<{ $unread: boolean }>`
  display: flex;
  flex-direction: column;
  gap: 6px;
  padding: 12px 14px;
  border-bottom: 1px solid var(--line);
  background: ${({ $unread }) => ($unread ? 'var(--accent-bg)' : 'transparent')};

  &:last-child {
    border-bottom: 0;
  }
`;
