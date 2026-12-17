import styled from 'styled-components';

export const Wrapper = styled.div`
  position: relative;
`;

export const Trigger = styled.button`
  position: relative;
  display: grid;
  place-items: center;
  width: 36px;
  height: 36px;
  background: var(--panel);
  border: 1px solid var(--line);
  border-radius: var(--radius-sm);
`;

export const Badge = styled.span`
  position: absolute;
  top: -5px;
  right: -5px;
  background: var(--err);
  color: #fff;
  font-size: 10px;
  border-radius: 9px;
  padding: 0 5px;
  line-height: 16px;
`;

export const Dropdown = styled.div`
  position: absolute;
  right: 0;
  top: 44px;
  z-index: 60;
  width: 360px;
  max-width: calc(100vw - 32px);
  background: var(--panel);
  border: 1px solid var(--line);
  border-radius: var(--radius);
  box-shadow: var(--shadow);
  overflow: hidden;
`;

export const DropHead = styled.div`
  display: flex;
  align-items: center;
  justify-content: space-between;
  padding: 10px 12px;
  border-bottom: 1px solid var(--line);
  font-weight: 600;
`;

export const Entry = styled.button<{ $unread: boolean }>`
  display: flex;
  flex-direction: column;
  gap: 2px;
  width: 100%;
  text-align: left;
  background: ${({ $unread }) => ($unread ? 'var(--accent-bg)' : 'transparent')};
  border: 0;
  border-bottom: 1px solid var(--line);
  padding: 10px 12px;

  &:hover {
    background: var(--panel2);
  }
`;

export const Foot = styled.div`
  padding: 8px 12px;
  text-align: center;
`;
