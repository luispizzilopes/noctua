import styled from 'styled-components';

export const Screen = styled.div`
  min-height: 100vh;
  display: grid;
  place-items: center;
  padding: 16px;
`;

export const Card = styled.div`
  width: 440px;
  max-width: 100%;
  display: flex;
  flex-direction: column;
  gap: 16px;
  background: var(--panel);
  border: 1px solid var(--line);
  border-radius: var(--radius);
  box-shadow: var(--shadow);
  padding: 28px;

  h1 {
    margin: 0;
    font-size: 18px;
  }
  p {
    margin: 0;
    color: var(--muted);
    font-size: 13px;
  }
`;

export const TokenBox = styled.code`
  display: block;
  word-break: break-all;
  background: var(--bg2);
  border: 1px solid var(--line);
  border-radius: var(--radius-sm);
  padding: 10px;
`;

export const Form = styled.form`
  display: flex;
  flex-direction: column;
  gap: 16px;

  h1 {
    margin: 0;
    font-size: 18px;
  }
  p {
    margin: 0;
    color: var(--muted);
    font-size: 13px;
  }
`;
