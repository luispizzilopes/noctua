import { Trash2 } from 'lucide-react';
import { Link } from 'react-router-dom';
import { Button, Chip, Muted, Row } from '../../../../components/common';
import { notificationPriorities, notificationTypes } from '../../../../data/notificationTypes';
import type {
  NotificationAction,
  NotificationResponse,
} from '../../../../services/notification/notificationService';
import { formatDateTime } from '../../../../utils/formatters';
import { notificationLink } from '../../../../utils/notificationLink';
import { Item, UnreadDot } from './NotificationItem.styles';

const ACTION_LABEL: Record<NotificationAction, string> = {
  Approve: 'Aprovar',
  Reject: 'Rejeitar',
  Rerun: 'Reexecutar',
  Reactivate: 'Reativar automação',
  RunNow: 'Executar agora',
  OpenSettings: 'Abrir configuração',
  GrantPermission: 'Liberar permissão',
  ExtendCallback: 'Prorrogar +24 h',
};

interface NotificationItemProps {
  notification: NotificationResponse;
  busy: boolean;
  onAction: (notification: NotificationResponse, action: NotificationAction) => void;
  onRead: (notification: NotificationResponse) => void;
  onDelete: (notification: NotificationResponse) => void;
}

export function NotificationItem({
  notification,
  busy,
  onAction,
  onRead,
  onDelete,
}: NotificationItemProps) {
  const type = notificationTypes[notification.type];
  const priority = notificationPriorities[notification.priority];
  const link = notificationLink(notification);
  // Só navegam (sem ação do servidor): levam à configuração da automação.
  const navigates = (action: NotificationAction) =>
    action === 'OpenSettings' || action === 'GrantPermission';
  const settingsLink = notification.automationId
    ? `/automations/${notification.automationId}`
    : null;

  return (
    <Item
      $unread={!notification.read}
      $rail={priority.tone === 'err' ? 'err' : priority.tone === 'warn' ? 'warn' : 'none'}
    >
      <Row $wrap $gap={8}>
        {!notification.read && <UnreadDot aria-label="Não lida" role="img" />}
        <strong>
          {notification.title}
          {notification.count > 1 ? ` (${notification.count}×)` : ''}
        </strong>
        <Chip tone={priority.tone}>{priority.label}</Chip>
        <Chip>{type?.label ?? notification.type}</Chip>
        {notification.resolved && <Chip tone="ok">Resolvida</Chip>}
        <Muted>{formatDateTime(notification.lastAtUtc)}</Muted>
      </Row>
      <div>{notification.message}</div>
      {notification.automationName && <Muted>Automação: {notification.automationName}</Muted>}
      <Row $wrap $gap={8}>
        {link && (
          <Link to={link} onClick={() => !notification.read && onRead(notification)}>
            Abrir
          </Link>
        )}
        {!notification.read && (
          <Button size="sm" onClick={() => onRead(notification)}>
            Marcar como lida
          </Button>
        )}
        {!notification.resolved &&
          notification.actions.map((action) =>
            navigates(action) ? (
              settingsLink && (
                <Link key={action} to={settingsLink}>
                  <Button size="sm">{ACTION_LABEL[action]}</Button>
                </Link>
              )
            ) : (
              <Button
                key={action}
                size="sm"
                variant={action === 'Approve' ? 'ok' : action === 'Reject' ? 'danger' : 'ghost'}
                disabled={busy}
                onClick={() => onAction(notification, action)}
              >
                {ACTION_LABEL[action]}
              </Button>
            ),
          )}
        <Button
          size="sm"
          variant="ghost"
          aria-label={`Excluir notificação: ${notification.title}`}
          disabled={busy}
          onClick={() => onDelete(notification)}
        >
          <Trash2 size={14} /> Excluir
        </Button>
      </Row>
    </Item>
  );
}
