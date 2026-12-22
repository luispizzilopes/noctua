import styled from 'styled-components';

export const Name = styled.div`
  font-weight: 500;
`;

export const Tags = styled.div`
  display: flex;
  flex-wrap: wrap;
  gap: 4px;
  margin-top: 4px;
`;

export const Checkbox = styled.input`
  width: 16px;
  height: 16px;
  accent-color: var(--accent);
  cursor: pointer;
`;
