import styled from 'styled-components';

export const Stack = styled.div<{ $gap?: number }>`
  display: flex;
  flex-direction: column;
  gap: ${({ $gap = 16 }) => $gap}px;
`;

export const Row = styled.div<{ $gap?: number; $wrap?: boolean }>`
  display: flex;
  align-items: center;
  gap: ${({ $gap = 10 }) => $gap}px;
  flex-wrap: ${({ $wrap }) => ($wrap ? 'wrap' : 'nowrap')};
`;

export const FormGrid = styled.div<{ $min?: number }>`
  display: grid;
  grid-template-columns: repeat(auto-fit, minmax(${({ $min = 200 }) => $min}px, 1fr));
  gap: 12px;
`;

export const Muted = styled.span`
  color: var(--muted);
  font-size: 12.5px;
`;

export const Spacer = styled.span`
  flex: 1;
`;

export const ListItem = styled.div`
  display: flex;
  align-items: center;
  gap: 12px;
  padding: 10px 0;
  border-bottom: 1px solid var(--line);

  &:last-child {
    border-bottom: 0;
  }
`;

export const Code = styled.code`
  font-family: var(--font-mono);
  font-size: 12.5px;
  word-break: break-all;
`;
