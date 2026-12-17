import styled from 'styled-components';

export const Bar = styled.header`
  display: flex;
  align-items: center;
  gap: 12px;
  padding: 14px 24px;
  border-bottom: 1px solid var(--line);
  background: var(--bg);

  h1 {
    margin: 0;
    font-size: 18px;
    font-weight: 600;
  }

  @media (max-width: 860px) {
    padding: 12px 16px;
  }
`;

export const Spacer = styled.div`
  flex: 1;
`;

export const IconButton = styled.button`
  display: grid;
  place-items: center;
  width: 36px;
  height: 36px;
  background: var(--panel);
  border: 1px solid var(--line);
  border-radius: var(--radius-sm);
`;

export const MenuButton = styled(IconButton)`
  display: none;

  @media (max-width: 860px) {
    display: grid;
  }
`;
