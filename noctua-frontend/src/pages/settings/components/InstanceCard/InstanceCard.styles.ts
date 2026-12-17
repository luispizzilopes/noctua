import styled from 'styled-components';

// Fatos da instância como lista de rótulo e valor: o olho percorre uma coluna só, sem chips soltos e sem frases coladas.
export const Facts = styled.dl`
  display: grid;
  grid-template-columns: max-content minmax(0, 1fr);
  margin: 0;

  dt,
  dd {
    margin: 0;
    padding: 11px 0;
    border-bottom: 1px solid var(--line);
    display: flex;
    align-items: center;
    min-height: 44px;
  }

  dt {
    color: var(--muted);
    font-size: 12.5px;
    padding-right: 32px;
  }

  dd {
    min-width: 0;
    gap: 10px;
    font-size: 13.5px;
    overflow-wrap: anywhere;
  }
`;

// Aviso sobre a disponibilidade: faixa lateral na cor do tom, texto em duas linhas (o que acontece e como resolver).
export const Notice = styled.div<{ $tone: 'ok' | 'warn' }>`
  display: flex;
  flex-direction: column;
  gap: 4px;
  margin-top: 16px;
  padding: 12px 14px;
  border-left: 2px solid var(--${({ $tone }) => $tone});
  background: var(--${({ $tone }) => $tone}-bg);
  border-radius: 0 var(--radius-sm) var(--radius-sm) 0;
  font-size: 13px;
  line-height: 1.5;

  strong {
    font-weight: 500;
  }

  span {
    color: var(--muted);
  }
`;

export const Access = styled.div`
  display: flex;
  align-items: center;
  justify-content: space-between;
  gap: 16px;
  flex-wrap: wrap;
  margin-top: 20px;
  padding-top: 20px;
  border-top: 1px solid var(--line);
`;

export const AccessText = styled.div`
  display: flex;
  flex-direction: column;
  gap: 2px;
  min-width: 0;
  flex: 1 1 280px;

  strong {
    font-weight: 500;
    font-size: 13.5px;
  }
`;
