import styled from 'styled-components';

export const List = styled.div`
  display: flex;
  flex-direction: column;
  gap: 20px;
`;

export const Row = styled.div<{ $user: boolean }>`
  display: flex;
  gap: 12px;
  align-items: flex-start;
  justify-content: ${({ $user }) => ($user ? 'flex-end' : 'flex-start')};
`;

export const Avatar = styled.div`
  flex-shrink: 0;
  display: grid;
  place-items: center;
  width: 32px;
  height: 32px;
  border: 1px solid var(--line);
  border-radius: 8px;
  background: var(--panel);
  color: var(--text);
`;

export const Bubble = styled.div<{ $user: boolean }>`
  max-width: min(640px, 100%);
  padding: ${({ $user }) => ($user ? '10px 14px' : '4px 0')};
  white-space: pre-wrap;
  overflow-wrap: anywhere;
  line-height: 22px;
  background: ${({ $user }) => ($user ? 'var(--panel2)' : 'transparent')};
  border: ${({ $user }) => ($user ? '1px solid var(--line)' : '0')};
  border-radius: 12px;
`;

export const Suggestions = styled.div`
  display: flex;
  flex-wrap: wrap;
  gap: 8px;
  margin-top: 12px;
`;

export const Thinking = styled.div`
  display: flex;
  align-items: center;
  gap: 12px;
  color: var(--muted);
`;
