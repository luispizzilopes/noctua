import styled from 'styled-components';
import { Link as RouterLink } from 'react-router-dom';

export const Line = styled.div`
  display: flex;
  align-items: center;
  gap: 6px;
  line-height: 1.6;
`;

export const Dot = styled.span<{ $tone: 'ok' | 'warn' | 'err' | 'dim' }>`
  width: 8px;
  height: 8px;
  flex-shrink: 0;
  border-radius: 50%;
  background: var(--${({ $tone }) => $tone});
`;

export const FixLink = styled(RouterLink)`
  margin-left: auto;
  font-size: 11.5px;
`;
