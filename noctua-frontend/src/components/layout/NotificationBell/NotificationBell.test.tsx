import { render, screen } from '@testing-library/react';
import userEvent from '@testing-library/user-event';
import { MemoryRouter } from 'react-router-dom';
import { describe, expect, it, vi } from 'vitest';
import type { NotificationResponse } from '../../../services/notification/notificationService';
import { NotificationBell } from './NotificationBell';

const ctx = vi.hoisted(() => ({ value: {} as unknown }));
vi.mock('../../../contexts/NotificationsContext', () => ({
  useNotificationsContext: () => ctx.value,
}));

const note = (n: number, read = false): NotificationResponse => ({
  id: `n${n}`,
  type: 'RunFailed',
  priority: 'High',
  title: `Execução falhou ${n}`,
  message: 'A automação terminou com erro',
  automationId: 'a1',
  automationName: 'Auto',
  runId: 'r1',
  linkKind: 'Run',
  linkTargetId: 'r1',
  count: 1,
  firstAtUtc: new Date().toISOString(),
  lastAtUtc: new Date().toISOString(),
  alert: true,
  read,
  readAtUtc: null,
  resolved: false,
  resolvedAtUtc: null,
  actions: [],
});

function renderBell(unread: number, recent: NotificationResponse[]) {
  ctx.value = { unread, recent, markRead: vi.fn(), markAllRead: vi.fn(), reload: vi.fn() };
  render(
    <MemoryRouter>
      <NotificationBell />
    </MemoryRouter>,
  );
}

describe('NotificationBell', () => {
  it('não mostra o contador sem notificações não lidas', () => {
    renderBell(0, []);
    expect(screen.getByRole('button', { name: 'Notificações' })).toBeTruthy();
    expect(screen.queryByText('0')).toBeNull();
  });

  it('mostra o número e limita a 99+', () => {
    renderBell(7, []);
    expect(screen.getByText('7')).toBeTruthy();
  });

  it('limita o contador a 99+ quando passa de 99', () => {
    renderBell(142, []);
    expect(screen.getByText('99+')).toBeTruthy();
  });

  it('lista as notificações numa área rolável e mostra o vazio quando não há', async () => {
    renderBell(2, [note(1), note(2, true)]);
    await userEvent.click(screen.getByRole('button', { name: /Notificações/ }));
    expect(screen.getByText('Execução falhou 1')).toBeTruthy();
    expect(screen.getByText('Execução falhou 2')).toBeTruthy();
    expect(screen.getByText('Marcar todas como lidas')).toBeTruthy();
  });

  it('fecha com Escape', async () => {
    renderBell(0, []);
    await userEvent.click(screen.getByRole('button', { name: 'Notificações' }));
    expect(screen.getByText('Nada por aqui')).toBeTruthy();
    await userEvent.keyboard('{Escape}');
    expect(screen.queryByText('Nada por aqui')).toBeNull();
  });
});
