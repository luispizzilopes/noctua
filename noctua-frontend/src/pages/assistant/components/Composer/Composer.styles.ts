import styled from 'styled-components';

export const Box = styled.form`
  display: flex;
  flex-direction: column;
  gap: 8px;
  padding: 12px;
  background: var(--panel);
  border: 1px solid var(--line-strong);
  border-radius: 14px;
  transition:
    border-color var(--fast) var(--ease),
    box-shadow var(--fast) var(--ease);

  &:focus-within {
    border-color: var(--accent);
    box-shadow: 0 0 0 3px var(--accent-bg);
  }

  textarea {
    width: 100%;
    min-height: 56px;
    max-height: 220px;
    resize: none;
    background: transparent;
    border: 0;
    outline: none;
    font-size: 15px;
    line-height: 22px;
  }
`;

export const Bar = styled.div`
  display: flex;
  align-items: center;
  justify-content: space-between;
  gap: 12px;
  flex-wrap: wrap;
`;
