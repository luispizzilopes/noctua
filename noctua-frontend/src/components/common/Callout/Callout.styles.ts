import styled from 'styled-components';

export const Box = styled.div`
  display: flex;
  gap: 12px;
  align-items: flex-start;
  padding: 14px 16px;
  border: 1px solid var(--line);
  border-left: 2px solid var(--accent);
  border-radius: var(--radius);
  background: var(--panel);

  > svg {
    flex-shrink: 0;
    margin-top: 1px;
    color: var(--accent2);
  }

  strong {
    display: block;
    font-size: 14px;
    font-weight: 500;
  }

  p {
    margin: 2px 0 0;
    color: var(--muted);
    font-size: 13px;
    line-height: 1.5;
  }
`;
