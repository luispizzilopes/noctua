import { render, screen } from '@testing-library/react';
import { MemoryRouter } from 'react-router-dom';
import { describe, expect, it, vi } from 'vitest';
import { SidebarStatus } from './SidebarStatus';

const instance = vi.hoisted(() => ({ value: {} as unknown }));
vi.mock('../../../contexts/InstanceContext', () => ({ useInstance: () => instance.value }));

const base = {
  version: '1',
  dataFolder: '/x',
  timeZoneId: 'UTC',
  availability: null,
};

function renderStatus() {
  render(
    <MemoryRouter>
      <SidebarStatus />
    </MemoryRouter>,
  );
}

describe('SidebarStatus', () => {
  it('mostra a fila com uma execução rodando', () => {
    const queue = { running: 1, queued: 0, waiting: 0, maxConcurrentRuns: 2, pausedUntilUtc: null };
    instance.value = {
      status: {
        ...base,
        claudeCode: {
          installed: true,
          version: '2.1',
          accessMode: 'Account',
          ready: true,
          message: null,
        },
        queue,
      },
      queue,
      loading: false,
      error: null,
    };
    renderStatus();
    expect(screen.getByText('Fila: 1 rodando')).toBeTruthy();
    expect(screen.getByText('Claude Code 2.1')).toBeTruthy();
  });

  it('aponta para Configurações quando o Claude não está pronto', () => {
    const queue = { running: 0, queued: 0, waiting: 0, maxConcurrentRuns: 2, pausedUntilUtc: null };
    instance.value = {
      status: {
        ...base,
        claudeCode: {
          installed: true,
          version: '2.1',
          accessMode: 'Account',
          ready: false,
          message: 'Faça login',
        },
        queue,
      },
      queue,
      loading: false,
      error: null,
    };
    renderStatus();
    expect(screen.getByText('Claude Code sem acesso')).toBeTruthy();
    expect(screen.getByRole('link', { name: 'Resolver' }).getAttribute('href')).toBe('/settings');
    expect(screen.getByText('Fila: ociosa')).toBeTruthy();
  });
});
