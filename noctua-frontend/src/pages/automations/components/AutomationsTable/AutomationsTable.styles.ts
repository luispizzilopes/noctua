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

export const Description = styled.div`
  margin-top: 2px;
`;

export const FolderLabel = styled.div`
  display: flex;
  align-items: center;
  gap: 4px;
  margin-top: 4px;
  max-width: 100%;
  color: var(--muted);
  font-size: 12.5px;

  svg {
    flex-shrink: 0;
  }

  span {
    overflow: hidden;
    text-overflow: ellipsis;
    white-space: nowrap;
  }
`;
