import styled from 'styled-components';
import { NavLink } from 'react-router-dom';

export const Aside = styled.aside<{ $open: boolean }>`
  background: var(--sidebar);
  border-right: 1px solid var(--line);
  display: flex;
  flex-direction: column;
  padding: 20px 12px 16px;
  width: 248px;
  overflow-y: auto;

  @media (max-width: 860px) {
    position: fixed;
    inset: 0 auto 0 0;
    z-index: 50;
    transform: translateX(${({ $open }) => ($open ? '0' : '-100%')});
    transition: transform var(--enter) var(--ease);
  }
`;

export const Brand = styled.div`
  padding: 0 8px 20px;
`;

export const SectionLabel = styled.div`
  color: var(--dim);
  font-size: 12px;
  line-height: 16px;
  padding: 24px 8px 8px;
`;

export const Link = styled(NavLink)`
  display: flex;
  align-items: center;
  gap: 10px;
  height: 36px;
  padding: 0 8px;
  margin-bottom: 2px;
  border-radius: 8px;
  color: var(--muted);
  text-decoration: none;
  transition:
    background-color var(--fast) var(--ease),
    color var(--fast) var(--ease);

  svg {
    flex-shrink: 0;
    color: var(--dim);
    transition: color var(--fast) var(--ease);
  }
  &:hover {
    background: var(--panel);
    color: var(--text);
  }
  &.active {
    background: var(--panel2);
    color: var(--text);
    box-shadow: var(--highlight);
  }
  &.active svg {
    color: var(--accent);
  }
`;

export const Footer = styled.div`
  margin-top: auto;
  padding: 16px 8px 0;
  border-top: 1px solid var(--line);
  font-size: 13px;
  color: var(--muted);
`;

export const Backdrop = styled.div`
  display: none;

  @media (max-width: 860px) {
    display: block;
    position: fixed;
    inset: 0;
    z-index: 40;
    background: rgba(0, 0, 0, 0.55);
  }
`;
