import styled from 'styled-components';
import { PHONE } from '../../styles/breakpoints';

// A página ocupa a altura útil da janela (menos o cabeçalho de 64px e o respiro de 32px de cima e de baixo): o título e o campo de
// mensagem ficam fixos e só o chat rola.
export const Page = styled.div<{ $chatting: boolean }>`
  display: flex;
  flex-direction: column;
  gap: 16px;
  height: calc(100dvh - 128px);
  min-height: 420px;

  @media (max-width: 860px) {
    height: calc(100dvh - 104px);
  }

  /* No celular o chat é o que importa: a página encosta nas bordas e, com a conversa aberta, o título some e sobram só os
     botões numa linha (a automação em edição continua indicada, em uma linha). */
  @media ${PHONE} {
    gap: 8px;
    min-height: 0;
    height: calc(100dvh - 80px);
    margin: -12px -8px 0;

    > :first-child {
      margin-bottom: 0;
      flex-wrap: nowrap;
      gap: 8px;

      h2 {
        font-size: 18px;
        line-height: 24px;
      }
      p {
        overflow: hidden;
        text-overflow: ellipsis;
        white-space: nowrap;
      }
      > div:first-child {
        min-width: 0;
        flex: 1;
        display: ${({ $chatting }) => ($chatting ? 'none' : 'block')};
      }
      > div:last-child {
        width: auto;
        margin-left: auto;
        flex: ${({ $chatting }) => ($chatting ? '1' : '0 0 auto')};
        justify-content: flex-end;

        > * {
          flex: 0 0 auto;
        }
        button {
          height: 28px;
          min-height: 0;
          padding: 0 10px;
          gap: 6px;
          font-size: 12px;
        }
        svg {
          width: 13px;
          height: 13px;
        }
        a {
          font-size: 12px;
        }
      }
    }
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

  @media ${PHONE} {
    font-size: 13px;
    line-height: 20px;
    gap: 16px;
    padding-right: 4px;
  }
`;

export const Footer = styled.div`
  flex-shrink: 0;
  display: flex;
  flex-direction: column;
  gap: 8px;

  @media ${PHONE} {
    gap: 6px;

    /* O aviso de consumo ocupa espaço que o teclado já come. */
    > :last-child {
      display: none;
    }
  }
`;

export const Intro = styled.div`
  display: flex;
  flex-direction: column;
  align-items: flex-start;
  gap: 16px;
  padding: 24px 0 8px;

  @media ${PHONE} {
    padding-top: 8px;
    gap: 12px;

    h3 {
      font-size: 20px;
      line-height: 28px;
    }
  }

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
