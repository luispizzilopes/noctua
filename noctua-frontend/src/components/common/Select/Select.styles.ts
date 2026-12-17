import styled, { keyframes } from 'styled-components';

export { Hint } from '../Input/Input.styles';

const rise = keyframes`
  from { opacity: 0; transform: translateY(-4px); }
  to { opacity: 1; transform: translateY(0); }
`;

export const Field = styled.div`
  display: flex;
  flex-direction: column;
  gap: 6px;
  min-width: 0;
`;

export const Label = styled.span`
  font-size: 13px;
  color: var(--muted);
`;

export const Trigger = styled.button<{ $invalid: boolean; $open: boolean }>`
  display: flex;
  align-items: center;
  justify-content: space-between;
  gap: 8px;
  width: 100%;
  height: 36px;
  padding: 0 10px 0 12px;
  text-align: left;
  font-size: 14px;
  color: var(--text);
  background: var(--panel2);
  border: 1px solid
    ${({ $invalid, $open }) => ($invalid ? 'var(--err)' : $open ? 'var(--accent)' : 'var(--line)')};
  border-radius: 8px;
  box-shadow: ${({ $open }) => ($open ? '0 0 0 3px var(--accent-bg)' : 'none')};
  transition:
    border-color var(--fast) var(--ease),
    box-shadow var(--fast) var(--ease);

  &:hover:not(:disabled) {
    border-color: ${({ $open }) => ($open ? 'var(--accent)' : 'var(--line-strong)')};
  }
  &:focus-visible {
    outline: none;
    border-color: var(--accent);
    box-shadow: 0 0 0 3px var(--accent-bg);
  }
  &:disabled {
    opacity: 0.5;
  }

  span {
    flex: 1;
    min-width: 0;
    overflow: hidden;
    text-overflow: ellipsis;
    white-space: nowrap;
  }

  svg {
    flex-shrink: 0;
    color: var(--dim);
    transition: transform var(--fast) var(--ease);
    transform: rotate(${({ $open }) => ($open ? '180deg' : '0')});
  }
`;

export const Placeholder = styled.span`
  color: var(--dim);
`;

export const Menu = styled.ul<{ $up: boolean }>`
  position: fixed;
  z-index: 300;
  margin: 0;
  padding: 4px;
  list-style: none;
  max-height: 280px;
  overflow-y: auto;
  background: var(--panel);
  border: 1px solid var(--line-strong);
  border-radius: 10px;
  box-shadow: var(--shadow);
  transform-origin: ${({ $up }) => ($up ? 'bottom' : 'top')};
  animation: ${rise} 160ms var(--ease);
`;

export const Option = styled.li<{ $active: boolean; $selected: boolean }>`
  display: flex;
  align-items: center;
  gap: 8px;
  min-height: 32px;
  padding: 6px 8px;
  font-size: 14px;
  line-height: 20px;
  border-radius: 6px;
  cursor: pointer;
  color: ${({ $selected }) => ($selected ? 'var(--text)' : 'var(--muted)')};
  background: ${({ $active }) => ($active ? 'var(--panel2)' : 'transparent')};

  span {
    flex: 1;
    min-width: 0;
    overflow-wrap: anywhere;
  }
  svg {
    flex-shrink: 0;
    color: var(--accent);
  }
`;

export const Empty = styled.li`
  padding: 8px;
  font-size: 13px;
  color: var(--dim);
`;
