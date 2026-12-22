import styled from 'styled-components';

export const Wrapper = styled.div`
  position: relative;
`;

export const Suggestions = styled.ul`
  position: absolute;
  z-index: 20;
  left: 0;
  right: 0;
  top: calc(100% + 4px);
  margin: 0;
  padding: 4px;
  list-style: none;
  max-height: 220px;
  overflow-y: auto;
  background: var(--panel);
  border: 1px solid var(--line-strong);
  border-radius: var(--radius-sm);
  box-shadow: var(--shadow);
`;

export const Suggestion = styled.li<{ $active: boolean }>`
  display: flex;
  align-items: center;
  gap: 8px;
  padding: 6px 8px;
  border-radius: 6px;
  font-size: 13px;
  color: var(--text);
  cursor: pointer;
  background: ${({ $active }) => ($active ? 'var(--panel2)' : 'transparent')};

  small {
    margin-left: auto;
    color: var(--dim);
  }
`;

export const Swatch = styled.span<{ $color: string | null }>`
  width: 8px;
  height: 8px;
  border-radius: 50%;
  background: ${({ $color }) => $color ?? 'var(--line-strong)'};
  flex-shrink: 0;
`;
