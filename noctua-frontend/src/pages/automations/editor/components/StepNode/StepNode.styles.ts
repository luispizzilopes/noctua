import styled from 'styled-components';

export const Node = styled.div<{ $selected: boolean; $invalid: boolean }>`
  width: 230px;
  background: var(--panel);
  border: 1px solid
    ${({ $selected, $invalid }) => ($invalid ? 'var(--err)' : $selected ? 'var(--accent)' : 'var(--line)')};
  box-shadow: ${({ $selected }) => ($selected ? '0 0 0 2px var(--accent-bg)' : 'none')};
  border-radius: var(--radius);
  padding: 10px 12px;
  display: flex;
  flex-direction: column;
  gap: 6px;
  font-size: 13px;

  .react-flow__handle {
    width: 9px;
    height: 9px;
    background: var(--accent);
    border: 2px solid var(--panel);
  }
`;

export const Title = styled.div`
  display: flex;
  align-items: center;
  gap: 8px;
  font-weight: 500;

  span {
    overflow: hidden;
    text-overflow: ellipsis;
    white-space: nowrap;
  }
`;

export const Meta = styled.div`
  display: flex;
  flex-wrap: wrap;
  gap: 4px;
`;

export const Key = styled.code`
  color: var(--dim);
  font-size: 11px;
`;
