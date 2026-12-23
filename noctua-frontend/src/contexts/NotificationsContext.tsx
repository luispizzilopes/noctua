import {
  createContext,
  useCallback,
  useContext,
  useEffect,
  useMemo,
  useState,
  type ReactNode,
} from 'react';
import { useToast } from '../components/common';
import {
  notificationService,
  type NotificationResponse,
} from '../services/notification/notificationService';
import { useOnReconnect, useRealtimeEvent } from './RealtimeContext';

const RECENT_LIMIT = 8;

interface NotificationsContextValue {
  unread: number;
  recent: NotificationResponse[];
  markRead: (id: string) => Promise<void>;
  markAllRead: () => Promise<void>;
  reload: () => void;
}

const NotificationsContext = createContext<NotificationsContextValue | null>(null);

// Contador de não lidas, lista recente e avisos na tela (RN-N01, RN-N03, RN-N10).
export function NotificationsProvider({ children }: { children: ReactNode }) {
  const toast = useToast();
  const [unread, setUnread] = useState(0);
  const [recent, setRecent] = useState<NotificationResponse[]>([]);

  const load = useCallback(async () => {
    try {
      const [count, page] = await Promise.all([
        notificationService.getUnreadCount(),
        notificationService.getAll({}, 1, RECENT_LIMIT),
      ]);
      setUnread(count);
      setRecent(page.items);
    } catch {
      // o sino só fica desatualizado até o próximo evento
    }
  }, []);

  useEffect(() => {
    load();
  }, [load]);
  useOnReconnect(load);

  useRealtimeEvent('NotificationCreated', (notification) => {
    setRecent((current) =>
      [notification, ...current.filter((n) => n.id !== notification.id)].slice(0, RECENT_LIMIT),
    );
    if (!notification.read) setUnread((current) => current + 1);
    // Aviso na tela só para prioridade alta e média, e só quando não está silenciada (RN-N08, RN-N10).
    if (notification.alert && notification.priority !== 'Low') {
      toast.show(
        `${notification.title}: ${notification.message}`,
        notification.priority === 'High' ? 'error' : 'info',
      );
    }
  });

  useRealtimeEvent('NotificationUpdated', (notification) => {
    setRecent((current) => current.map((n) => (n.id === notification.id ? notification : n)));
  });

  useRealtimeEvent('NotificationsRead', (event) => {
    setUnread(event.unread);
    setRecent((current) =>
      current.map((n) => (event.all || event.ids.includes(n.id) ? { ...n, read: true } : n)),
    );
  });

  // Excluídas (RN-N13): saem do sino e o contador se ajusta; o que faltar da lista recente volta no próximo carregamento.
  useRealtimeEvent('NotificationsDeleted', (event) => {
    setUnread(event.unread);
    setRecent((current) => (event.all ? [] : current.filter((n) => !event.ids.includes(n.id))));
    if (!event.all) void load();
  });

  const markRead = useCallback(async (id: string) => {
    await notificationService.markRead(id);
  }, []);

  const markAllRead = useCallback(async () => {
    await notificationService.markAllRead();
  }, []);

  const value = useMemo(
    () => ({ unread, recent, markRead, markAllRead, reload: load }),
    [unread, recent, markRead, markAllRead, load],
  );

  return <NotificationsContext.Provider value={value}>{children}</NotificationsContext.Provider>;
}

export function useNotificationsContext() {
  const ctx = useContext(NotificationsContext);
  if (!ctx)
    throw new Error('useNotificationsContext deve ser usado dentro de NotificationsProvider');
  return ctx;
}
