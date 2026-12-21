import styled from 'styled-components';

export const Box = styled.div<{ $framed?: boolean }>`
  display: flex;
  flex-direction: column;
  align-items: center;
  gap: 8px;
  padding: 48px 16px;
  text-align: center;
  color: var(--muted);
  ${({ $framed }) =>
    $framed &&
    'border: 1px dashed var(--line-strong); border-radius: var(--radius); padding: 56px 16px;'}

  > svg {
    color: var(--dim);
    margin-bottom: 8px;
  }
  h3 {
    margin: 0;
    color: var(--text);
    font-size: 16px;
    font-weight: 500;
  }
  p {
    margin: 0;
    font-size: 14px;
    max-width: 36ch;
  }
`;
