import styled from 'styled-components';

export const Section = styled.section`
  display: flex;
  flex-direction: column;
  gap: 8px;

  h4 {
    margin: 0;
    color: var(--muted);
    font-size: 12.5px;
    font-weight: 600;
  }

  p {
    margin: 0;
    color: var(--muted);
    font-size: 13px;
    line-height: 1.5;
  }

  b {
    color: var(--text);
    font-weight: 600;
  }
`;

export const Effects = styled.ul`
  display: flex;
  flex-direction: column;
  gap: 4px;
  margin: 0;
  padding: 10px 12px;
  list-style: none;
  font-size: 13px;
  background: var(--warn-bg);
  border-radius: var(--radius-sm);

  li {
    overflow-wrap: anywhere;
  }

  span {
    color: var(--muted);
  }
`;

export const Variables = styled.div`
  display: grid;
  grid-template-columns: repeat(auto-fit, minmax(200px, 1fr));
  gap: 10px;
`;
