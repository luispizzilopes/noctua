import styled from 'styled-components';
import { Link as RouterLink } from 'react-router-dom';

export const Line = styled.div`
  display: flex;
  align-items: center;
  gap: 8px;
  min-height: 24px;
  line-height: 20px;

  svg {
    flex-shrink: 0;
  }
`;

export const Dot = styled.span<{ $tone: 'ok' | 'warn' | 'err' | 'dim' }>`
  width: 6px;
  height: 6px;
  margin: 0 5px;
  flex-shrink: 0;
  border-radius: 50%;
  background: var(--${({ $tone }) => $tone});
`;

export const FixLink = styled(RouterLink)`
  margin-left: auto;
  font-size: 12px;
`;
