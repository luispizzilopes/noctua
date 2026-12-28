import styled, { keyframes } from 'styled-components';
import { PHONE } from '../../../styles/breakpoints';

const fade = keyframes`
  from { opacity: 0; }
  to { opacity: 1; }
`;

const rise = keyframes`
  from { opacity: 0; transform: translateY(8px); }
  to { opacity: 1; transform: translateY(0); }
`;

export const Overlay = styled.div`
  position: fixed;
  inset: 0;
  z-index: 100;
  display: grid;
  place-items: center;
  padding: 16px;
  background: rgba(0, 0, 0, 0.6);
  animation: ${fade} 160ms var(--ease);

  @media ${PHONE} {
    place-items: end center;
    padding: 8px;
  }
`;

export const Box = styled.div<{ $wide: boolean }>`
  width: ${({ $wide }) => ($wide ? '720px' : '440px')};
  max-width: 100%;
  max-height: 90vh;
  overflow: auto;
  background: var(--panel);
  border: 1px solid var(--line-strong);
  border-radius: 16px;
  box-shadow: var(--shadow);
  padding: 24px;
  animation: ${rise} 220ms var(--ease);

  @media ${PHONE} {
    width: 100%;
    max-height: calc(100dvh - 32px);
    overscroll-behavior: contain;
    padding: 18px 16px;
  }
`;

export const Title = styled.h2`
  margin: 0 0 16px;
  font-size: 18px;
  line-height: 24px;
  font-weight: 500;
`;

export const Actions = styled.div`
  display: flex;
  justify-content: flex-end;
  gap: 8px;
  margin-top: 24px;

  flex-wrap: wrap;
`;
