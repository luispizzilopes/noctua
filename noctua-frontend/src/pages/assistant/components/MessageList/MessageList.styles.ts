import styled, { keyframes } from 'styled-components';
import { PHONE } from '../../../../styles/breakpoints';

export const List = styled.div`
  display: flex;
  flex-direction: column;
  gap: 20px;
`;

// Usuário e Claude ficam um embaixo do outro, no mesmo lado: o que muda é o avatar e o fundo da mensagem.
export const Row = styled.div`
  display: flex;
  gap: 12px;
  align-items: flex-start;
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

  @media ${PHONE} {
    font-size: 13px;
    line-height: 20px;
    padding: ${({ $user }) => ($user ? '8px 12px' : '2px 0')};
  }
`;

export const Suggestions = styled.div`
  display: flex;
  flex-wrap: wrap;
  gap: 8px;
  margin-top: 12px;
`;

const bounce = keyframes`
  0%,
  80%,
  100% {
    opacity: 0.3;
    transform: translateY(0);
  }
  40% {
    opacity: 1;
    transform: translateY(-3px);
  }
`;

// Alinhada ao centro do avatar da coruja (32px) para o texto e o ícone ficarem na mesma linha.
export const Thinking = styled.div`
  display: flex;
  align-items: center;
  gap: 8px;
  min-height: 32px;
  color: var(--muted);
`;

export const Dots = styled.span`
  display: inline-flex;
  align-items: center;
  gap: 4px;

  i {
    width: 5px;
    height: 5px;
    background: var(--accent);
    border-radius: 50%;
    animation: ${bounce} 1.2s var(--ease) infinite;
  }
  i:nth-child(2) {
    animation-delay: 0.15s;
  }
  i:nth-child(3) {
    animation-delay: 0.3s;
  }

  @media (prefers-reduced-motion: reduce) {
    i {
      animation-duration: 2.4s;
    }
  }
`;
