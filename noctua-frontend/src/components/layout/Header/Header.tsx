import { Menu, Moon, Sun } from 'lucide-react';
import { matchPath, useLocation } from 'react-router-dom';
import { navItems } from '../../../data/navItems';
import { useTheme } from '../../../contexts/ThemeContext';
import { NotificationBell } from '../NotificationBell/NotificationBell';
import { Bar, IconButton, MenuButton, Spacer } from './Header.styles';

function titleFor(pathname: string): string {
  const item = navItems.find((nav) =>
    matchPath({ path: nav.path, end: nav.end ?? false }, pathname),
  );
  return item?.label ?? 'Noctua';
}

export function Header({ onMenu }: { onMenu: () => void }) {
  const { pathname } = useLocation();
  const { theme, toggleTheme } = useTheme();

  return (
    <Bar>
      <MenuButton type="button" aria-label="Abrir menu" onClick={onMenu}>
        <Menu size={18} />
      </MenuButton>
      <h1>{titleFor(pathname)}</h1>
      <Spacer />
      <NotificationBell />
      <IconButton
        type="button"
        aria-label={theme === 'dark' ? 'Usar tema claro' : 'Usar tema escuro'}
        onClick={toggleTheme}
      >
        {theme === 'dark' ? <Sun size={16} /> : <Moon size={16} />}
      </IconButton>
    </Bar>
  );
}
