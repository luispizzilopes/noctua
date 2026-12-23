import { useEffect, useState } from 'react';
import { Trash2 } from 'lucide-react';
import {
  Button,
  Card,
  ConfirmDialog,
  EmptyState,
  FormError,
  Loading,
  Muted,
  PageHeader,
  Select,
  Tabs,
  useToast,
} from '../../components/common';
import { RejectModal } from '../../components/forms/RejectModal/RejectModal';
import { useNotificationsContext } from '../../contexts/NotificationsContext';
import { notificationPriorities, notificationTypes } from '../../data/notificationTypes';
import { useAutomations } from '../../hooks/useAutomations';
import { useNotificationActions, useNotifications } from '../../hooks/useNotifications';
import type {
  NotificationPriority,
  NotificationType,
} from '../../services/automation/automationNotificationService';
import type {
  NotificationAction,
  NotificationResponse,
} from '../../services/notification/notificationService';
import type { RejectMode } from '../../types/run';
import { NotificationItem } from './components/NotificationItem/NotificationItem';
import { DayLabel, Filters, Pager, Toolbar } from './NotificationsPage.styles';

const READ_TABS = [
  { id: 'all', label: 'Todas' },
  { id: 'false', label: 'Não lidas' },
  { id: 'true', label: 'Lidas' },
];

const dayFormat = new Intl.DateTimeFormat('pt-BR', { day: 'numeric', month: 'long' });

function dayLabel(iso: string): string {
  const date = new Date(iso);
  const start = (d: Date) => new Date(d.getFullYear(), d.getMonth(), d.getDate()).getTime();
  const diff = Math.round((start(new Date()) - start(date)) / 86_400_000);
  if (diff === 0) return 'Hoje';
  if (diff === 1) return 'Ontem';
  return dayFormat.format(date);
}

// Mantém a ordem da lista e abre um grupo novo a cada troca de dia.
function groupByDay(items: NotificationResponse[]) {
  const groups: { label: string; items: NotificationResponse[] }[] = [];
  for (const item of items) {
    const label = dayLabel(item.lastAtUtc);
    const last = groups[groups.length - 1];
    if (last?.label === label) last.items.push(item);
    else groups.push({ label, items: [item] });
  }
  return groups;
}

const TYPES = (Object.keys(notificationTypes) as NotificationType[]).filter(
  (t) => t !== 'QuietSummary' && t !== 'DailySummary',
);

export function NotificationsPage() {
  const toast = useToast();
  const { unread, recent } = useNotificationsContext();
  const { automations } = useAutomations({});
  const actions = useNotificationActions();
  const [type, setType] = useState<NotificationType | ''>('');
  const [priority, setPriority] = useState<NotificationPriority | ''>('');
  const [automationId, setAutomationId] = useState('');
  const [read, setRead] = useState<'' | 'true' | 'false'>('');
  const [page, setPage] = useState(1);
  const [busyId, setBusyId] = useState<string | null>(null);
  const [rejecting, setRejecting] = useState<NotificationResponse | null>(null);
  const [confirmingDeleteAll, setConfirmingDeleteAll] = useState(false);

  const list = useNotifications(
    {
      type: type || undefined,
      priority: priority || undefined,
      automationId: automationId || undefined,
      read: read === '' ? undefined : read === 'true',
    },
    page,
  );

  // Excluir o último item de uma página leva para a anterior em vez de mostrar uma página vazia.
  useEffect(() => {
    if (page > 1 && !list.loading && list.notifications.length === 0) setPage(page - 1);
  }, [page, list.loading, list.notifications.length]);

  const change =
    <T,>(set: (value: T) => void) =>
    (value: T) => {
      set(value);
      setPage(1);
    };

  async function handleAction(notification: NotificationResponse, action: NotificationAction) {
    if (action === 'Reject') {
      actions.act.reset();
      return setRejecting(notification);
    }
    setBusyId(notification.id);
    const result = await actions.act.execute(notification.id, action);
    setBusyId(null);
    if (result) toast.show('Ação executada.', 'success');
    else toast.show(actions.act.error ?? 'Não foi possível executar a ação.', 'error');
  }

  async function handleReject(mode: RejectMode, comment: string | null) {
    if (!rejecting) return;
    const result = await actions.act.execute(rejecting.id, 'Reject', mode, comment);
    if (result) {
      toast.show('Rejeitada.', 'success');
      setRejecting(null);
    }
  }

  async function handleRead(notification: NotificationResponse) {
    await actions.markRead.execute(notification.id);
  }

  async function handleDelete(notification: NotificationResponse) {
    setBusyId(notification.id);
    const done = await actions.remove.execute(notification.id);
    setBusyId(null);
    if (done === null) toast.show(actions.remove.error ?? 'Não foi possível excluir.', 'error');
    else toast.show('Notificação excluída.', 'success');
  }

  async function handleDeleteAll() {
    const done = await actions.removeAll.execute();
    if (done === null) return;
    setConfirmingDeleteAll(false);
    setPage(1);
    toast.show('Todas as notificações foram excluídas.', 'success');
  }

  async function handleReadAll() {
    const done = await actions.markAllRead.execute();
    if (done === null) toast.show(actions.markAllRead.error ?? 'Não foi possível marcar.', 'error');
  }

  return (
    <>
      <PageHeader
        title="Notificações"
        subtitle="O que exige a sua atenção, com agrupamento de eventos repetidos"
        actions={
          <>
            <Button
              disabled={unread === 0}
              loading={actions.markAllRead.loading}
              onClick={handleReadAll}
            >
              Marcar todas como lidas {unread > 0 ? `(${unread})` : ''}
            </Button>
            <Button
              variant="danger"
              disabled={recent.length === 0}
              onClick={() => {
                actions.removeAll.reset();
                setConfirmingDeleteAll(true);
              }}
            >
              <Trash2 size={14} /> Excluir todas
            </Button>
          </>
        }
      />
      <Toolbar>
        <Tabs
          items={READ_TABS.map((tab) => ({
            ...tab,
            label: tab.id === 'false' && unread > 0 ? `${tab.label} (${unread})` : tab.label,
          }))}
          active={read === '' ? 'all' : read}
          onChange={(id) => change(setRead)(id === 'all' ? '' : (id as 'true' | 'false'))}
        />
      </Toolbar>
      <Filters>
        <Select
          aria-label="Tipo"
          value={type}
          onChange={(e) => change(setType)(e.target.value as NotificationType | '')}
          options={[
            { value: '', label: 'Todos os tipos' },
            ...TYPES.map((t) => ({ value: t, label: notificationTypes[t].label })),
          ]}
        />
        <Select
          aria-label="Prioridade"
          value={priority}
          onChange={(e) => change(setPriority)(e.target.value as NotificationPriority | '')}
          options={[
            { value: '', label: 'Todas as prioridades' },
            ...(Object.keys(notificationPriorities) as NotificationPriority[]).map((p) => ({
              value: p,
              label: notificationPriorities[p].label,
            })),
          ]}
        />
        <Select
          aria-label="Automação"
          value={automationId}
          onChange={(e) => change(setAutomationId)(e.target.value)}
          options={[
            { value: '', label: 'Todas as automações' },
            ...automations.map((a) => ({ value: a.id, label: a.name })),
          ]}
        />
      </Filters>
      <Card>
        {list.loading && list.notifications.length === 0 && <Loading />}
        <FormError message={list.error} />
        {!list.loading && !list.error && list.notifications.length === 0 && (
          <EmptyState
            title={read === 'false' ? 'Tudo em dia' : 'Nenhuma notificação'}
            description={
              read === 'false'
                ? 'Você não tem notificações por ler.'
                : 'Quando algo exigir a sua atenção, aparece aqui.'
            }
          />
        )}
        {groupByDay(list.notifications).map((group) => (
          <section key={group.label}>
            <DayLabel>{group.label}</DayLabel>
            {group.items.map((notification) => (
              <NotificationItem
                key={notification.id}
                notification={notification}
                busy={busyId === notification.id}
                onAction={handleAction}
                onRead={handleRead}
                onDelete={handleDelete}
              />
            ))}
          </section>
        ))}
        {list.totalPages > 1 && (
          <Pager>
            <Muted>
              Página {page} de {list.totalPages}
            </Muted>
            <Button size="sm" disabled={page <= 1} onClick={() => setPage(page - 1)}>
              Anterior
            </Button>
            <Button size="sm" disabled={page >= list.totalPages} onClick={() => setPage(page + 1)}>
              Próxima
            </Button>
          </Pager>
        )}
      </Card>
      {confirmingDeleteAll && (
        <ConfirmDialog
          title="Excluir todas as notificações"
          confirmLabel="Excluir todas"
          danger
          loading={actions.removeAll.loading}
          error={actions.removeAll.error}
          onConfirm={handleDeleteAll}
          onCancel={() => setConfirmingDeleteAll(false)}
        >
          Todas as notificações da central serão apagadas, inclusive as não lidas e as que ainda
          pedem uma ação. As aprovações, execuções e automações continuam como estão.
        </ConfirmDialog>
      )}
      {rejecting && (
        <RejectModal
          loading={actions.act.loading}
          error={actions.act.error}
          onReject={handleReject}
          onClose={() => setRejecting(null)}
        />
      )}
    </>
  );
}
