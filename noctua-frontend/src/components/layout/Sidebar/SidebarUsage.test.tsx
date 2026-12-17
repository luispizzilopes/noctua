import { render, screen } from '@testing-library/react';
import userEvent from '@testing-library/user-event';
import { MemoryRouter } from 'react-router-dom';
import { beforeEach, describe, expect, it, vi } from 'vitest';
import { initials } from './GitProfile';
import { SidebarStatus } from './SidebarStatus';

const instance = vi.hoisted(() => ({ value: {} as Record<string, unknown> }));
vi.mock('../../../contexts/InstanceContext', () => ({ useInstance: () => instance.value }));

const queue = { running: 0, queued: 0, waiting: 0, maxConcurrentRuns: 2, pausedUntilUtc: null };
const status = {
  version: '1',
  dataFolder: '/x',
  timeZoneId: 'UTC',
  availability: null,
  queue,
  claudeCode: {
    installed: true,
    version: '2.1.287',
    accessMode: 'Account',
    ready: true,
    message: null,
  },
};

const inHours = (hours: number) => new Date(Date.now() + hours * 3_600_000).toISOString();

function setup(extra: Record<string, unknown>) {
  instance.value = {
    status,
    queue,
    loading: false,
    error: null,
    usage: null,
    gitProfile: null,
    refreshingUsage: false,
    usageError: null,
    refreshUsage: vi.fn(),
    ...extra,
  };
  render(
    <MemoryRouter>
      <SidebarStatus />
    </MemoryRouter>,
  );
}

describe('SidebarStatus: uso do plano e perfil de git', () => {
  beforeEach(() => {
    instance.value = {};
  });

  it('mostra a versão do Claude e os medidores de sessão e semana com o reinício', () => {
    setup({
      usage: {
        fiveHour: { utilization: 0.12, resetsAtUtc: inHours(3), expired: false },
        sevenDay: { utilization: 0.55, resetsAtUtc: inHours(60), expired: false },
        capturedAtUtc: new Date().toISOString(),
      },
    });

    expect(screen.getByText('Claude Code 2.1.287')).toBeTruthy();
    expect(
      screen.getByRole('progressbar', { name: 'Sessão (5 h)' }).getAttribute('aria-valuenow'),
    ).toBe('12');
    expect(screen.getByRole('progressbar', { name: 'Semana' }).getAttribute('aria-valuenow')).toBe(
      '55',
    );
    expect(screen.getByText('12%')).toBeTruthy();
    expect(screen.getByText('55%')).toBeTruthy();
    expect(screen.getAllByText(/Reinicia/).length).toBe(2);
  });

  it('janela que já reiniciou volta a 0% e indica nova janela', () => {
    setup({
      usage: {
        fiveHour: { utilization: 0.9, resetsAtUtc: inHours(-1), expired: false },
        sevenDay: { utilization: 0.3, resetsAtUtc: inHours(50), expired: false },
        capturedAtUtc: new Date().toISOString(),
      },
    });

    expect(
      screen.getByRole('progressbar', { name: 'Sessão (5 h)' }).getAttribute('aria-valuenow'),
    ).toBe('0');
    expect(screen.getByText('Nova janela')).toBeTruthy();
  });

  it('sem leitura, explica e o botão atualiza o uso', async () => {
    const refreshUsage = vi.fn();
    setup({ usage: { fiveHour: null, sevenDay: null, capturedAtUtc: null }, refreshUsage });

    expect(screen.getByText(/Ainda sem leitura/)).toBeTruthy();
    await userEvent.click(screen.getByRole('button', { name: 'Atualizar o uso do plano' }));

    expect(refreshUsage).toHaveBeenCalledTimes(1);
  });

  it('desabilita o botão enquanto atualiza e mostra o erro da atualização', () => {
    setup({ refreshingUsage: true, usageError: 'O Claude Code não está pronto' });

    expect(
      (screen.getByRole('button', { name: 'Atualizar o uso do plano' }) as HTMLButtonElement)
        .disabled,
    ).toBe(true);
    expect(screen.getByRole('alert').textContent).toMatch(/não está pronto/);
  });

  it('não mostra o uso quando o Claude não está pronto', () => {
    instance.value = {
      status: { ...status, claudeCode: { ...status.claudeCode, ready: false } },
      queue,
      loading: false,
      error: null,
      usage: null,
      gitProfile: null,
    };
    render(
      <MemoryRouter>
        <SidebarStatus />
      </MemoryRouter>,
    );

    expect(screen.queryByRole('button', { name: 'Atualizar o uso do plano' })).toBeNull();
  });

  it('mostra o perfil de git com nome e e-mail', () => {
    setup({ gitProfile: { name: 'Ana Souza', email: 'ana@exemplo.com' } });

    expect(screen.getByText('Ana Souza')).toBeTruthy();
    expect(screen.getByText('ana@exemplo.com')).toBeTruthy();
    expect(screen.getByText('AS')).toBeTruthy();
  });

  it('avisa quando o git não tem perfil configurado', () => {
    setup({ gitProfile: { name: null, email: null } });

    expect(screen.getByText('Git sem perfil')).toBeTruthy();
    expect(screen.getByText('user.name não configurado')).toBeTruthy();
  });

  it('usa só o e-mail quando não há nome', () => {
    setup({ gitProfile: { name: null, email: 'ana@exemplo.com' } });

    expect(screen.getByText('ana@exemplo.com')).toBeTruthy();
    expect(screen.getByText('AN')).toBeTruthy();
  });
});

describe('initials', () => {
  it('pega a primeira e a última inicial', () => {
    expect(initials('Luis Felipe Lopes', null)).toBe('LL');
    expect(initials('Ana', null)).toBe('AN');
    expect(initials(null, null)).toBe('?');
  });
});
