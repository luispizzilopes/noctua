import styled from 'styled-components';

export const Panel = styled.section`
  display: flex;
  flex-direction: column;
  gap: 12px;
  padding: 14px 16px;
  border: 1px solid var(--border);
  border-radius: 10px;
  background: var(--surface);
`;

export const Head = styled.div`
  display: flex;
  align-items: center;
  flex-wrap: wrap;
  gap: 10px;

  strong {
    font-weight: 500;
  }

  > button {
    margin-left: auto;
  }
`;

export const Facts = styled.dl`
  display: grid;
  grid-template-columns: repeat(auto-fit, minmax(160px, 1fr));
  gap: 8px 16px;
  margin: 0;

  dt {
    color: var(--muted);
    font-size: 12px;
  }
  dd {
    margin: 2px 0 0;
    font-variant-numeric: tabular-nums;
  }
`;

export const Attempts = styled.ol`
  display: flex;
  flex-direction: column;
  gap: 6px;
  margin: 0;
  padding: 0;
  list-style: none;

  li {
    display: grid;
    grid-template-columns: 44px 150px 56px 70px 1fr;
    gap: 10px;
    align-items: baseline;
    font-size: 13px;
  }

  li > span:last-child {
    color: var(--muted);
    overflow-wrap: anywhere;
  }

  @media (max-width: 720px) {
    li {
      grid-template-columns: 40px 1fr 56px;
    }
    li > span:nth-child(4),
    li > span:last-child {
      grid-column: 2 / -1;
    }
  }
`;
