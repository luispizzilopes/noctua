import styled from 'styled-components';

export const Profile = styled.div`
  display: flex;
  align-items: center;
  gap: 10px;
  min-width: 0;
`;

export const Avatar = styled.div`
  flex-shrink: 0;
  display: grid;
  place-items: center;
  width: 32px;
  height: 32px;
  font-size: 12px;
  font-weight: 500;
  color: var(--text);
  background: var(--panel2);
  border: 1px solid var(--line-strong);
  border-radius: 50%;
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
