import type { NotificationResponse } from '../services/notification/notificationService';

// Para onde o atalho da notificação leva (NotificationLinkKind).
export function notificationLink(
  notification: Pick<NotificationResponse, 'linkKind' | 'linkTargetId'>,
): string | null {
  if (!notification.linkTargetId) return null;
  switch (notification.linkKind) {
    case 'Run':
    case 'RunLog':
      return `/runs/${notification.linkTargetId}`;
    case 'Automation':
      return `/automations/${notification.linkTargetId}`;
    default:
      return null;
  }
}
