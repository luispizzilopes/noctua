import styled from 'styled-components';

export const TagField = styled.div`
  display: flex;
  flex-wrap: wrap;
  gap: 6px;
  align-items: center;
  background: var(--bg2);
  border: 1px solid var(--line);
  border-radius: var(--radius-sm);
  padding: 6px 8px;

  input {
    flex: 1;
    min-width: 120px;
    background: none;
    border: 0;
    outline: none;
    font-size: 14px;
  }
`;

export const Chips = styled.span`
  display: inline-flex;
  align-items: center;
  gap: 4px;
  background: var(--accent-bg);
  color: var(--accent2);
  border-radius: 20px;
  padding: 2px 6px 2px 10px;
  font-size: 12px;
`;

export const Remove = styled.button`
  display: grid;
  place-items: center;
  background: none;
  border: 0;
  padding: 0;
  color: inherit;
`;
