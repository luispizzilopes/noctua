import { useEffect, useRef, useState } from 'react';
import { Link, useNavigate } from 'react-router-dom';
import { Bell } from 'lucide-react';
import { OwlMark } from '../../common';
import { useNotificationsContext } from '../../../contexts/NotificationsContext';
import { notificationLink } from '../../../utils/notificationLink';
import { formatRelative } from '../../../utils/formatters';
import {
  Badge,
  DropHead,
  Dropdown,
  Empty,
  Entry,
  EntryTop,
  Foot,
  List,
  Message,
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
    const onKey = (event: KeyboardEvent) => {
      if (event.key === 'Escape') setOpen(false);
    };
    document.addEventListener('mousedown', close);
    document.addEventListener('keydown', onKey);
    return () => {
      document.removeEventListener('mousedown', close);
      document.removeEventListener('keydown', onKey);
    };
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
        $unread={unread > 0}
        aria-label={unread > 0 ? `Notificações: ${unread} não lidas` : 'Notificações'}
        aria-expanded={open}
        onClick={() => setOpen((current) => !current)}
      >
        <Bell size={16} />
        {unread > 0 && <Badge aria-hidden="true">{unread > 99 ? '99+' : unread}</Badge>}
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
          <List>
            {recent.length === 0 && (
              <Empty>
                <OwlMark size={32} />
                Nada por aqui
              </Empty>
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
                <EntryTop>
                  <strong>
                    {notification.title}
                    {notification.count > 1 ? ` (${notification.count})` : ''}
                  </strong>
                  <time dateTime={notification.lastAtUtc}>
                    {formatRelative(notification.lastAtUtc)}
                  </time>
                </EntryTop>
                <Message>{notification.message}</Message>
              </Entry>
            ))}
          </List>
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
