import { render, screen } from '@testing-library/react';
import { describe, expect, it } from 'vitest';
import type { ApprovalResponse } from '../../../../types/run';
import { ApprovalHistory } from './ApprovalHistory';

const BASE: ApprovalResponse = {
  id: 'a1',
  stepRunId: 's1',
  sourceStepKey: 'pesquisa',
  itemIndex: null,
  nextStepKey: 'plano',
  requestedAtUtc: '2026-12-22T10:00:00Z',
  expiresAtUtc: '2026-12-23T10:00:00Z',
  warnedAtUtc: null,
  decidedAtUtc: '2026-12-23T10:00:00Z',
  decision: 'AutoApproved',
  comment: 'prazo vencido',
  onExpire: 'Continue',
  extensionCount: 1,
  maxExtensions: 3,
};

describe('ApprovalHistory', () => {
  it('marca a aprovação automática no histórico', () => {
    render(
      <ApprovalHistory approvals={[BASE]} stepNames={{ pesquisa: 'Pesquisa', plano: 'Plano' }} />,
    );

    expect(screen.getByText('Aprovada automaticamente')).toBeTruthy();
    expect(screen.getByText(/Pesquisa → Plano/)).toBeTruthy();
    expect(screen.getByText(/prazo vencido/)).toBeTruthy();
    expect(screen.getByText(/prorrogada 1 vez/)).toBeTruthy();
  });

  it('não mostra nada enquanto só há aprovação pendente', () => {
    const { container } = render(
      <ApprovalHistory
        approvals={[{ ...BASE, decision: 'Pending', decidedAtUtc: null }]}
        stepNames={{}}
      />,
    );

    expect(container.textContent).toBe('');
  });
});
