import styled from 'styled-components';

export const Box = styled.section`
  background: var(--panel);
  border: 1px solid var(--line);
  border-radius: var(--radius);
  padding: 20px;
`;

export const Heading = styled.h3`
  display: flex;
  align-items: center;
  gap: 8px;
  margin: 0 0 16px;
  font-size: 14px;
  line-height: 20px;
  font-weight: 500;
  color: var(--text);
`;

export const Spacer = styled.span`
  flex: 1;
`;
