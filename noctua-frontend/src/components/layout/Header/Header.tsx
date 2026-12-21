import { Menu, Moon, Sun } from 'lucide-react';
import { useEffect, useState } from 'react';
import { useTheme } from '../../../contexts/ThemeContext';
import { NotificationBell } from '../NotificationBell/NotificationBell';
import { Bar, Clock, IconButton, MenuButton, Spacer } from './Header.styles';

const weekdayFormat = new Intl.DateTimeFormat('pt-BR', { weekday: 'long' });
const dateFormat = new Intl.DateTimeFormat('pt-BR', { day: 'numeric', month: 'long' });
const timeFormat = new Intl.DateTimeFormat('pt-BR', { hour: '2-digit', minute: '2-digit' });

// Relógio que só muda de minuto em minuto, no começo de cada minuto.
function useNow() {
  const [now, setNow] = useState(() => new Date());
  useEffect(() => {
    let timer: ReturnType<typeof setTimeout>;
    const schedule = () => {
      setNow(new Date());
      timer = setTimeout(schedule, 60_000 - (Date.now() % 60_000) + 50);
    };
    timer = setTimeout(schedule, 60_000 - (Date.now() % 60_000) + 50);
    return () => clearTimeout(timer);
  }, []);
  return now;
}

interface HeaderProps {
  menuOpen: boolean;
  menuId: string;
  onMenu: () => void;
}

export function Header({ menuOpen, menuId, onMenu }: HeaderProps) {
  const now = useNow();
  const { theme, toggleTheme } = useTheme();

  return (
    <Bar>
      <MenuButton
        type="button"
        aria-label="Abrir menu"
        aria-expanded={menuOpen}
        aria-controls={menuId}
        onClick={onMenu}
      >
        <Menu size={18} />
      </MenuButton>
      <Clock dateTime={now.toISOString()}>
        <strong>{weekdayFormat.format(now)}</strong>
        <span>{dateFormat.format(now)}</span>
        <span aria-hidden>·</span>
        <span>{timeFormat.format(now)}</span>
      </Clock>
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
