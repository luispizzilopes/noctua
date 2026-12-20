import styled from 'styled-components';

export const Profile = styled.div`
  flex: 1;
  display: flex;
  align-items: center;
  gap: 10px;
  min-width: 0;
  height: 40px;
  padding: 0 10px 0 8px;
  background: var(--panel);
  border: 1px solid var(--line);
  border-radius: 10px;
`;

export const Avatar = styled.div`
  flex-shrink: 0;
  display: grid;
  place-items: center;
  width: 24px;
  height: 24px;
  background: rgba(240, 80, 50, 0.12);
  border-radius: 6px;
`;

export const Who = styled.div`
  min-width: 0;
  display: flex;
  flex-direction: column;

  strong {
    font-weight: 500;
    font-size: 13px;
    line-height: 18px;
    color: var(--text);
    overflow: hidden;
    text-overflow: ellipsis;
    white-space: nowrap;
  }

  span {
    font-size: 12px;
    line-height: 16px;
    color: var(--dim);
    overflow: hidden;
    text-overflow: ellipsis;
    white-space: nowrap;
  }
`;

export const Mini = styled.div`
  display: grid;
  place-items: center;
  width: 40px;
  height: 40px;
  background: var(--panel);
  border: 1px solid var(--line);
  border-radius: 10px;
`;
