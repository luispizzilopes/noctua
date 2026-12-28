import styled from 'styled-components';
import { PHONE } from '../../../../../styles/breakpoints';

// Cabeçalho do app, cabeçalho da automação, abas e barra de ferramentas: o que sobra da tela é do diagrama, para a página
// não ganhar rolagem própria. Avisos acima (pendências, erros) podem empurrar um pouco; nunca abaixo de MIN.
const FLOW_HEIGHT = 'max(420px, calc(100vh - 300px))';

export const Layout = styled.div`
  display: grid;
  grid-template-columns: minmax(0, 1fr) 600px;
  gap: 16px;
  align-items: start;

  @media (max-width: 1280px) {
    grid-template-columns: 1fr;
  }
`;

export const Canvas = styled.div`
  height: ${FLOW_HEIGHT};
  background: var(--bg2);
  border: 1px solid var(--line);
  border-radius: var(--radius);
  overflow: hidden;

  @media ${PHONE} {
    height: 60dvh;
  }
`;

export const Side = styled.div`
  background: var(--panel);
  border: 1px solid var(--line);
  border-radius: var(--radius);
  padding: 24px;
  height: ${FLOW_HEIGHT};
  overflow: auto;

  @media (max-width: 1280px) {
    height: auto;
  }

  @media ${PHONE} {
    padding: 16px;
  }
`;

export const Toolbar = styled.div`
  display: flex;
  gap: 8px;
  flex-wrap: wrap;
  align-items: center;
  margin-bottom: 12px;
`;

export const Notice = styled.div<{ $tone: 'warn' | 'err' }>`
  background: var(--${({ $tone }) => $tone}-bg);
  color: var(--${({ $tone }) => $tone});
  border-radius: var(--radius-sm);
  padding: 8px 12px;
  font-size: 12.5px;
  margin-bottom: 12px;
`;
