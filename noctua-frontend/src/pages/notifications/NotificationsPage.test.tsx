import { render, screen, waitFor, within } from '@testing-library/react';
import userEvent from '@testing-library/user-event';
import { MemoryRouter } from 'react-router-dom';
import { beforeEach, describe, expect, it, vi } from 'vitest';
import { ToastProvider } from '../../components/common';
import {
  notificationService,
  type NotificationResponse,
} from '../../services/notification/notificationService';
import { NotificationsPage } from './NotificationsPage';

vi.mock('../../services/notification/notificationService', async (importOriginal) => ({
  ...(await importOriginal<typeof import('../../services/notification/notificationService')>()),
  notificationService: {
    getAll: vi.fn(),
    getUnreadCount: vi.fn(),
    markRead: vi.fn(),
    markAllRead: vi.fn(),
    remove: vi.fn(),
    removeAll: vi.fn(),
    act: vi.fn(),
  },
}));

const context = vi.hoisted(() => ({ recent: [] as unknown[] }));
vi.mock('../../contexts/NotificationsContext', () => ({
  useNotificationsContext: () => ({ unread: 1, recent: context.recent }),
}));
vi.mock('../../contexts/RealtimeContext', () => ({
  useRealtimeEvent: vi.fn(),
  useOnReconnect: vi.fn(),
}));
vi.mock('../../hooks/useAutomations', () => ({ useAutomations: () => ({ automations: [] }) }));

const service = vi.mocked(notificationService);

const notification: NotificationResponse = {
  id: 'n1',
  type: 'RunFailed',
  priority: 'High',
  title: 'Execução falhou',
  message: 'A etapa quebrou',
  automationId: 'a1',
  automationName: 'Preço do MacBook',
  runId: 'r1',
  linkKind: 'Run',
  linkTargetId: 'r1',
  count: 1,
  firstAtUtc: '2026-12-23T10:00:00Z',
  lastAtUtc: '2026-12-23T10:00:00Z',
  alert: true,
  read: false,
  readAtUtc: null,
  resolved: false,
  resolvedAtUtc: null,
  actions: [],
};

function renderPage() {
  render(
    <ToastProvider>
      <MemoryRouter>
        <NotificationsPage />
      </MemoryRouter>
    </ToastProvider>,
  );
}

describe('NotificationsPage — exclusão (RN-N13)', () => {
  beforeEach(() => {
    vi.resetAllMocks();
    context.recent = [notification];
    service.getAll.mockResolvedValue({
      items: [notification],
      totalCount: 1,
      totalPages: 1,
      page: 1,
      pageSize: 20,
    } as never);
  });

  it('exclui uma notificação pelo botão do item', async () => {
    service.remove.mockResolvedValue(undefined);
    renderPage();

    await userEvent.click(
      await screen.findByRole('button', { name: 'Excluir notificação: Execução falhou' }),
    );

    await waitFor(() => expect(service.remove).toHaveBeenCalledWith('n1'));
    expect(await screen.findByText('Notificação excluída.')).toBeTruthy();
  });

  it('só exclui todas depois de confirmar', async () => {
    service.removeAll.mockResolvedValue(undefined);
    renderPage();
    await screen.findByRole('button', { name: 'Excluir notificação: Execução falhou' });

    await userEvent.click(screen.getByRole('button', { name: /Excluir todas/ }));
    expect(service.removeAll).not.toHaveBeenCalled();
    expect(screen.getByText(/Todas as notificações da central serão apagadas/)).toBeTruthy();

    await userEvent.click(
      within(screen.getByRole('dialog')).getByRole('button', { name: 'Excluir todas' }),
    );

    await waitFor(() => expect(service.removeAll).toHaveBeenCalledTimes(1));
    expect(await screen.findByText('Todas as notificações foram excluídas.')).toBeTruthy();
  });

  it('cancelar a confirmação não exclui nada', async () => {
    renderPage();
    await screen.findByRole('button', { name: 'Excluir notificação: Execução falhou' });

    await userEvent.click(screen.getByRole('button', { name: /Excluir todas/ }));
    await userEvent.click(screen.getByRole('button', { name: 'Cancelar' }));

    expect(service.removeAll).not.toHaveBeenCalled();
  });

  it('com a central vazia, "Excluir todas" fica desabilitado', async () => {
    context.recent = [];
    service.getAll.mockResolvedValue({
      items: [],
      totalCount: 0,
      totalPages: 0,
      page: 1,
      pageSize: 20,
    } as never);
    renderPage();

    expect(
      (screen.getByRole('button', { name: /Excluir todas/ }) as HTMLButtonElement).disabled,
    ).toBe(true);
  });
});
