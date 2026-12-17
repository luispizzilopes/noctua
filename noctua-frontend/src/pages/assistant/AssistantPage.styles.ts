import styled from 'styled-components';

// A página ocupa a altura útil da janela (menos o cabeçalho de 64px e o respiro de 32px de cima e de baixo): o título
// e o campo de mensagem ficam fixos e só o chat rola.
export const Page = styled.div`
  display: flex;
  flex-direction: column;
  gap: 16px;
  max-width: 840px;
  height: calc(100dvh - 128px);
  min-height: 420px;

  @media (max-width: 860px) {
    height: calc(100dvh - 104px);
  }
`;

export const Thread = styled.div`
  flex: 1;
  min-height: 0;
  overflow-y: auto;
  overscroll-behavior: contain;
  display: flex;
  flex-direction: column;
  gap: 24px;
  padding: 0 12px 8px 0;
`;

export const Footer = styled.div`
  flex-shrink: 0;
  display: flex;
  flex-direction: column;
  gap: 8px;
`;

export const Intro = styled.div`
  display: flex;
  flex-direction: column;
  align-items: flex-start;
  gap: 16px;
  padding: 24px 0 8px;

  h3 {
    margin: 0;
    font-size: 24px;
    line-height: 32px;
    font-weight: 500;
    letter-spacing: -0.01em;
  }
  svg {
    color: var(--text);
  }
`;

export const Examples = styled.div`
  display: flex;
  flex-direction: column;
  gap: 8px;
  width: 100%;
`;

export const Example = styled.button`
  text-align: left;
  padding: 12px 16px;
  color: var(--muted);
  background: var(--panel);
  border: 1px solid var(--line);
  border-radius: 10px;
  transition:
    border-color var(--fast) var(--ease),
    color var(--fast) var(--ease),
    background-color var(--fast) var(--ease);

  &:hover:not(:disabled) {
    border-color: var(--line-strong);
    color: var(--text);
    background: var(--panel2);
  }
  &:disabled {
    opacity: 0.5;
  }
`;

export const Panels = styled.div`
  display: flex;
  flex-direction: column;
  gap: 16px;
`;

export const Notice = styled.div`
  padding: 12px 16px;
  background: var(--warn-bg);
  color: var(--warn);
  border-radius: 10px;
  font-size: 13px;
`;
