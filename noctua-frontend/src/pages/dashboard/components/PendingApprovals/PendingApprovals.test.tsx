import { render, screen, within } from '@testing-library/react';
import userEvent from '@testing-library/user-event';
import { MemoryRouter, Route, Routes } from 'react-router-dom';
import { afterEach, beforeEach, describe, expect, it, vi } from 'vitest';
import type { PendingApproval } from '../../../../services/dashboard/dashboardService';
import { PendingApprovals } from './PendingApprovals';

const NOW = new Date('2026-12-22T12:00:00Z');
const at = (hours: number) => new Date(NOW.getTime() + hours * 3_600_000).toISOString();

const BASE: PendingApproval = {
  runId: 'r1',
  automationId: 'a1',
  automationName: 'Novas features do Kerdos',
  sourceStepKey: 'plano',
  sourceStepName: 'Plano',
  nextStepKey: 'implementar',
  nextStepName: 'Implementar',
  requestedAtUtc: at(-2),
  expiresAtUtc: at(10),
  onExpire: 'Expire',
  extensionCount: 0,
  maxExtensions: 3,
  externalEffect: true,
};

function setup(patch: Partial<PendingApproval> = {}) {
  const handlers = { onApprove: vi.fn(), onReject: vi.fn(), onExtend: vi.fn() };
  render(
    <MemoryRouter>
      <Routes>
        <Route
          path="/"
          element={
            <PendingApprovals
              approvals={[{ ...BASE, ...patch }]}
              approving={false}
              extending={false}
              {...handlers}
            />
          }
        />
        <Route path="/runs/:id" element={<p>Detalhe da execução</p>} />
      </Routes>
    </MemoryRouter>,
  );
  return handlers;
}

describe('PendingApprovals', () => {
  beforeEach(() => {
    vi.useFakeTimers({ toFake: ['Date'] });
    vi.setSystemTime(NOW);
  });
  afterEach(() => vi.useRealTimers());

  it('mostra o nome da automação e quando entrou em pendência', () => {
    setup();

    const item = screen.getByRole('listitem');
    expect(within(item).getByText('Novas features do Kerdos')).toBeTruthy();
    expect(within(item).getByText(/Pendente desde/)).toBeTruthy();
  });

  it('prorroga em 1 h, aprova e rejeita', async () => {
    const { onApprove, onReject, onExtend } = setup();

    await userEvent.click(screen.getByRole('button', { name: /\+1 h/ }));
    await userEvent.click(screen.getByRole('button', { name: /Aprovar/ }));
    await userEvent.click(screen.getByRole('button', { name: /Rejeitar/ }));

    expect(onExtend).toHaveBeenCalledWith(expect.objectContaining({ runId: 'r1' }), 60);
    expect(onApprove).toHaveBeenCalledWith(expect.objectContaining({ runId: 'r1' }));
    expect(onReject).toHaveBeenCalledWith(expect.objectContaining({ runId: 'r1' }));
  });

  it('desabilita a prorrogação no limite', () => {
    setup({ extensionCount: 3 });
    expect((screen.getByRole('button', { name: /\+1 h/ }) as HTMLButtonElement).disabled).toBe(
      true,
    );
  });

  it('"Revisar" leva ao detalhe da execução', async () => {
    setup();

    await userEvent.click(screen.getByRole('button', { name: /Revisar/ }));

    expect(screen.getByText('Detalhe da execução')).toBeTruthy();
  });
});
