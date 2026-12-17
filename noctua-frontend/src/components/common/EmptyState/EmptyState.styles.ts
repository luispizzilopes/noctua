import styled from 'styled-components';

export const Box = styled.div`
  display: flex;
  flex-direction: column;
  align-items: center;
  gap: 8px;
  padding: 40px 16px;
  text-align: center;
  color: var(--muted);

  h3 {
    margin: 0;
    color: var(--text);
    font-size: 15px;
  }
  p {
    margin: 0;
    font-size: 13px;
  }
`;
