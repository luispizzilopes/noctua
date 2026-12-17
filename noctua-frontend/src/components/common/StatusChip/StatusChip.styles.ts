import styled from 'styled-components';

export const Status = styled.span<{ $color: string }>`
  display: inline-flex;
  align-items: center;
  gap: 8px;
  font-size: 13px;
  line-height: 16px;
  white-space: nowrap;
  color: var(--text);

  &::before {
    content: '';
    width: 6px;
    height: 6px;
    border-radius: 50%;
    background: var(--${({ $color }) => $color});
  }
`;
