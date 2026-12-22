import { render, screen } from '@testing-library/react';
import userEvent from '@testing-library/user-event';
import { describe, expect, it, vi } from 'vitest';
import type { ApprovalResponse, ApprovalReviewResponse, RunResponse } from '../../../../types/run';
import { ApprovalPanel } from './ApprovalPanel';

const APPROVAL: ApprovalResponse = {
  id: 'a1',
  stepRunId: 's1',
  sourceStepKey: 'pesquisa',
  itemIndex: null,
  nextStepKey: 'plano',
  requestedAtUtc: '2026-12-22T10:00:00Z',
  expiresAtUtc: '2026-12-23T10:00:00Z',
  warnedAtUtc: null,
  decidedAtUtc: null,
  decision: 'Pending',
  comment: null,
  onExpire: 'Expire',
  extensionCount: 0,
  maxExtensions: 3,
};

const REVIEW: ApprovalReviewResponse = {
  runId: 'r1',
  approvalId: 'a1',
  sourceStepKey: 'pesquisa',
  nextStepKey: 'implementar',
  nextStepName: 'Implementar',
  actionType: 'Code',
  unrestricted: false,
  repeatsPerItem: false,
  externalEffect: true,
  permissions: {
    readFiles: true,
    writeFiles: true,
    deleteFiles: false,
    webAccess: false,
    allowedSites: [],
    allowedCommands: ['git', 'dotnet test'],
    allowedMcpServers: [],
    pushCode: true,
  },
  workspace: { id: 'w1', name: 'Kerdos', path: '/work/kerdos' },
  expiresAtUtc: APPROVAL.expiresAtUtc,
  onExpire: 'Expire',
  extensionCount: 0,
  maxExtensions: 3,
};

const RUN = { steps: [] } as unknown as RunResponse;

function setup(
  patch: Partial<ApprovalResponse> = {},
  review: ApprovalReviewResponse | null = REVIEW,
) {
  const onExtend = vi.fn();
  render(
    <ApprovalPanel
      run={RUN}
      approval={{ ...APPROVAL, ...patch }}
      stepNames={{ pesquisa: 'Pesquisa', plano: 'Plano', implementar: 'Implementar' }}
      review={review}
      approving={false}
      error={null}
      extending={false}
      extendError={null}
      onApprove={vi.fn()}
      onReject={vi.fn()}
      onExtend={onExtend}
    />,
  );
  return { onExtend };
}

describe('ApprovalPanel', () => {
  it('lista o que a próxima etapa poderá fazer', () => {
    setup();

    const effects = screen.getByLabelText('O que a próxima etapa poderá fazer');
    expect(effects.textContent).toContain('Escreve arquivos');
    expect(effects.textContent).toContain('Envia código e abre PR');
    expect(effects.textContent).toContain('git, dotnet test');
    expect(effects.textContent).toContain('Kerdos (/work/kerdos)');
    expect(effects.textContent).not.toContain('Sem efeito externo');
  });

  it('marca "Sem efeito externo" numa etapa só de leitura', () => {
    setup(
      {},
      {
        ...REVIEW,
        externalEffect: false,
        workspace: null,
        permissions: {
          ...REVIEW.permissions,
          writeFiles: false,
          pushCode: false,
          allowedCommands: [],
          webAccess: true,
        },
      },
    );

    const effects = screen.getByLabelText('O que a próxima etapa poderá fazer');
    expect(effects.textContent).toContain('Sem efeito externo');
    expect(effects.textContent).toContain('qualquer site');
  });

  it('não mostra o resumo enquanto ele não chegou', () => {
    setup({}, null);
    expect(screen.queryByLabelText('O que a próxima etapa poderá fazer')).toBeNull();
  });

  it('prorroga em 1 h ou 24 h', async () => {
    const { onExtend } = setup();

    await userEvent.click(screen.getByRole('button', { name: /Prorrogar \+1 h/ }));
    await userEvent.click(screen.getByRole('button', { name: /Prorrogar \+24 h/ }));

    expect(onExtend.mock.calls).toEqual([[60], [1440]]);
    expect(screen.getByText('Prorrogações: 0 de 3')).toBeTruthy();
  });

  it('desabilita a prorrogação no limite', () => {
    setup({ extensionCount: 3 });

    expect(
      (screen.getByRole('button', { name: /Prorrogar \+1 h/ }) as HTMLButtonElement).disabled,
    ).toBe(true);
    expect(screen.getByText('Prorrogações: 3 de 3')).toBeTruthy();
  });

  it('diz o que acontece no prazo, conforme a política', () => {
    setup({ onExpire: 'Continue' });
    expect(screen.getByText(/a execução segue sozinha/)).toBeTruthy();
  });
});
