import { render, screen } from '@testing-library/react';
import userEvent from '@testing-library/user-event';
import { describe, expect, it, vi } from 'vitest';
import type { AutomationSummaryResponse } from '../../../../services/automation/automationService';
import { AutomationsTable } from './AutomationsTable';

function automation(patch: Partial<AutomationSummaryResponse>): AutomationSummaryResponse {
  return {
    id: 'a1',
    name: 'Pesquisa diária',
    description: null,
    tags: ['kerdos'],
    status: 'Draft',
    currentVersion: 1,
    stepCount: 2,
    triggerCount: 1,
    destination: null,
    hasUnrestrictedStep: false,
    createdAtUtc: '2026-12-01T10:00:00Z',
    updatedAtUtc: '2026-12-01T10:00:00Z',
    folderId: null,
    ...patch,
  };
}

function renderTable(
  item: AutomationSummaryResponse,
  handlers = { open: vi.fn(), action: vi.fn() },
) {
  render(
    <AutomationsTable
      automations={[item]}
      destinationName={() => null}
      busyId={null}
      onOpen={handlers.open}
      onAction={handlers.action}
    />,
  );
  return handlers;
}

describe('AutomationsTable', () => {
  it.each([
    ['Draft', 'Ativar'],
    ['Active', 'Pausar'],
    ['Paused', 'Retomar'],
    ['Suspended', 'Reativar'],
    ['Archived', 'Desarquivar'],
  ] as const)('oferece a ação principal certa para %s', (status, label) => {
    renderTable(automation({ status }));
    expect(screen.getByRole('button', { name: new RegExp(label) })).toBeTruthy();
  });

  it('não oferece arquivar para automação já arquivada', () => {
    renderTable(automation({ status: 'Archived' }));
    expect(screen.queryByRole('button', { name: 'Arquivar' })).toBeNull();
  });

  it('dispara a ação sem abrir a automação', async () => {
    const handlers = renderTable(automation({ status: 'Draft' }));
    await userEvent.click(screen.getByRole('button', { name: /Ativar/ }));
    expect(handlers.action).toHaveBeenCalledWith('activate', expect.objectContaining({ id: 'a1' }));
    expect(handlers.open).not.toHaveBeenCalled();
  });

  it('abre a automação ao clicar na linha e sinaliza etapa sem restrições', async () => {
    const handlers = renderTable(automation({ hasUnrestrictedStep: true }));
    expect(screen.getByText('Sem restrições')).toBeTruthy();
    await userEvent.click(screen.getByText('Pesquisa diária'));
    expect(handlers.open).toHaveBeenCalled();
  });
});
