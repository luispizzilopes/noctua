import styled from 'styled-components';

export const Content = styled.div``;

export const Layout = styled.div`
  display: grid;
  grid-template-columns: 220px minmax(0, 1fr);
  gap: 32px;
  align-items: start;

  section {
    scroll-margin-top: 16px;
  }

  @media (max-width: 860px) {
    grid-template-columns: minmax(0, 1fr);
    gap: 16px;

    > * {
      min-width: 0;
    }
  }
`;

export const SectionNav = styled.nav`
  position: sticky;
  top: 16px;
  display: flex;
  flex-direction: column;
  gap: 4px;

  @media (max-width: 860px) {
    position: static;
    flex-direction: row;
    overflow-x: auto;
  }
`;

export const NavButton = styled.button<{ $active: boolean }>`
  display: flex;
  align-items: flex-start;
  gap: 10px;
  padding: 8px 12px;
  border: 1px solid ${({ $active }) => ($active ? 'var(--line-strong)' : 'transparent')};
  border-radius: var(--radius-sm);
  background: ${({ $active }) => ($active ? 'var(--panel2)' : 'transparent')};
  color: ${({ $active }) => ($active ? 'var(--text)' : 'var(--muted)')};
  font-size: 13px;
  text-align: left;
  cursor: pointer;
  transition:
    background-color var(--fast) var(--ease),
    color var(--fast) var(--ease);

  svg {
    flex-shrink: 0;
    margin-top: 2px;
    color: ${({ $active }) => ($active ? 'var(--accent2)' : 'var(--dim)')};
  }

  small {
    display: block;
    margin-top: 1px;
    color: var(--dim);
    font-size: 11.5px;
  }

  &:hover {
    color: var(--text);
  }

  @media (max-width: 860px) {
    flex-shrink: 0;
    small {
      display: none;
    }
  }
`;
