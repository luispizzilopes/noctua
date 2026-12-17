import styled from 'styled-components';
import { NavLink } from 'react-router-dom';

export const Aside = styled.aside<{ $open: boolean }>`
  background: var(--bg2);
  border-right: 1px solid var(--line);
  display: flex;
  flex-direction: column;
  padding: 16px 12px;
  width: 232px;
  overflow-y: auto;

  @media (max-width: 860px) {
    position: fixed;
    inset: 0 auto 0 0;
    z-index: 50;
    transform: translateX(${({ $open }) => ($open ? '0' : '-100%')});
    transition: transform 0.2s;
  }
`;

export const Brand = styled.div`
  padding: 4px 8px 18px;
`;

export const SectionLabel = styled.div`
  color: var(--dim);
  font-size: 11px;
  text-transform: uppercase;
  letter-spacing: 0.08em;
  padding: 14px 10px 6px;
`;

export const Link = styled(NavLink)`
  display: flex;
  align-items: center;
  gap: 10px;
  padding: 8px 10px;
  border-radius: var(--radius-sm);
  color: var(--muted);
  text-decoration: none;

  &:hover {
    background: var(--panel);
    color: var(--text);
  }
  &.active {
    background: var(--accent-bg);
    color: var(--accent2);
  }
`;

export const Footer = styled.div`
  margin-top: auto;
  padding: 12px 10px;
  border-top: 1px solid var(--line);
  font-size: 12px;
  color: var(--muted);
`;

export const Backdrop = styled.div`
  display: none;

  @media (max-width: 860px) {
    display: block;
    position: fixed;
    inset: 0;
    z-index: 40;
    background: rgba(0, 0, 0, 0.5);
  }
`;
