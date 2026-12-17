import { useEffect, useRef, useState } from 'react';
import { Link, useNavigate } from 'react-router-dom';
import { Bell } from 'lucide-react';
import { Muted } from '../../common';
import { useNotificationsContext } from '../../../contexts/NotificationsContext';
import { notificationLink } from '../../../utils/notificationLink';
import { formatRelative } from '../../../utils/formatters';
import {
  Badge,
  DropHead,
  Dropdown,
  Entry,
  Foot,
  Trigger,
  Wrapper,
} from './NotificationBell.styles';

export function NotificationBell() {
  const { unread, recent, markRead, markAllRead } = useNotificationsContext();
  const navigate = useNavigate();
  const [open, setOpen] = useState(false);
  const wrapper = useRef<HTMLDivElement>(null);

  useEffect(() => {
    if (!open) return;
    const close = (event: MouseEvent) => {
      if (wrapper.current && !wrapper.current.contains(event.target as Node)) setOpen(false);
    };
    document.addEventListener('mousedown', close);
    return () => document.removeEventListener('mousedown', close);
  }, [open]);

  function handleOpen(id: string, read: boolean, link: string | null) {
    if (!read) void markRead(id);
    setOpen(false);
    navigate(link ?? '/notifications');
  }

  return (
    <Wrapper ref={wrapper}>
      <Trigger
        type="button"
        aria-label={unread > 0 ? `Notificações: ${unread} não lidas` : 'Notificações'}
        aria-expanded={open}
        onClick={() => setOpen((current) => !current)}
      >
        <Bell size={16} />
        {unread > 0 && <Badge>{unread > 99 ? '99+' : unread}</Badge>}
      </Trigger>
      {open && (
        <Dropdown role="dialog" aria-label="Notificações recentes">
          <DropHead>
            Notificações
            {unread > 0 && (
              <button type="button" onClick={() => void markAllRead()}>
                Marcar todas como lidas
              </button>
            )}
          </DropHead>
          {recent.length === 0 && (
            <Foot>
              <Muted>Nada por aqui.</Muted>
            </Foot>
          )}
          {recent.map((notification) => (
            <Entry
              key={notification.id}
              type="button"
              $unread={!notification.read}
              onClick={() =>
                handleOpen(notification.id, notification.read, notificationLink(notification))
              }
            >
              <strong>
                {notification.title}
                {notification.count > 1 ? ` (${notification.count})` : ''}
              </strong>
              <Muted>{notification.message}</Muted>
              <Muted>{formatRelative(notification.lastAtUtc)}</Muted>
            </Entry>
          ))}
          <Foot>
            <Link to="/notifications" onClick={() => setOpen(false)}>
              Ver todas
            </Link>
          </Foot>
        </Dropdown>
      )}
    </Wrapper>
  );
}
