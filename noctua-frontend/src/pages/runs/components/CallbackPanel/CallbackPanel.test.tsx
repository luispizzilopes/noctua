import { act, render, screen } from '@testing-library/react';
import userEvent from '@testing-library/user-event';
import { afterEach, beforeEach, describe, expect, it, vi } from 'vitest';
import { ToastProvider } from '../../../../components/common';
import type { CallbackWaitResponse, RunResponse } from '../../../../types/run';
import { CallbackPanel } from './CallbackPanel';

const NOW = new Date('2026-12-22T10:00:00Z');

const wait = (patch: Partial<CallbackWaitResponse> = {}): CallbackWaitResponse => ({
  id: 'w1',
  stepRunId: 's1',
  stepKey: 'relatorio',
  itemIndex: null,
  status: 'Pending',
  accepted: true,
  expiresAtUtc: '2026-12-22T11:00:00Z',
  extensions: 1,
  maxExtensions: 3,
  warnedAtUtc: null,
  consumedAtUtc: null,
  receivedManually: false,
  receivedBy: null,
  maskedPath: '/api/v1/callbacks/••••',
  ...patch,
});

const runWith = (patch: Partial<RunResponse> = {}): RunResponse =>
  ({
    state: 'Waiting',
    waitReason: 'Callback',
    steps: [],
    callbackWaits: [wait()],
    ...patch,
  }) as RunResponse;

const names = { relatorio: 'Relatório' };

function renderPanel(run: RunResponse, props: Partial<Parameters<typeof CallbackPanel>[0]> = {}) {
  const onExtend = vi.fn();
  const onSimulate = vi.fn();
  render(
    <ToastProvider>
      <CallbackPanel
        run={run}
        stepNames={names}
        onExtend={onExtend}
        onSimulate={onSimulate}
        {...props}
      />
    </ToastProvider>,
  );
  return { onExtend, onSimulate };
}

describe('CallbackPanel', () => {
  beforeEach(() => {
    vi.useFakeTimers();
    vi.setSystemTime(NOW);
  });
  afterEach(() => vi.useRealTimers());

  it('mostra o motivo "chamada", o prazo restante com contagem regressiva e o token mascarado', async () => {
    renderPanel(runWith());

    expect(screen.getByText('Aguardando · chamada')).toBeTruthy();
    expect(screen.getByText('1:00:00')).toBeTruthy();
    expect(screen.getByLabelText('Endereço do callback').textContent).toBe(
      '/api/v1/callbacks/••••',
    );
    expect(screen.getByText('1 de 3')).toBeTruthy();

    await act(async () => {
      vi.advanceTimersByTime(10_000);
    });

    expect(screen.getByText('59:50')).toBeTruthy();
  });

  it('o token nunca aparece na tela, só o caminho mascarado', () => {
    const { container } = render(
      <ToastProvider>
        <CallbackPanel run={runWith()} stepNames={names} onExtend={vi.fn()} onSimulate={vi.fn()} />
      </ToastProvider>,
    );

    expect(container.textContent).toContain('/api/v1/callbacks/••••');
    expect(container.textContent).not.toMatch(/callbacks\/[A-Za-z0-9_-]{20,}/);
  });

  it('"Prorrogar" pede a prorrogação em minutos', async () => {
    vi.useRealTimers();
    const { onExtend } = renderPanel(runWith());

    await userEvent.click(screen.getByRole('button', { name: 'Prorrogar +24 h' }));

    expect(onExtend).toHaveBeenCalledWith(1440);
  });

  it('no limite de prorrogações os botões ficam desabilitados e o limite é explicado', () => {
    renderPanel(runWith({ callbackWaits: [wait({ extensions: 3 })] }));

    expect(
      (screen.getByRole('button', { name: 'Prorrogar +1 h' }) as HTMLButtonElement).disabled,
    ).toBe(true);
    expect(screen.getByText(/limite de prorrogações desta etapa foi atingido/)).toBeTruthy();
  });

  it('o callback manual avisa que consome o token e só envia ao confirmar', async () => {
    vi.useRealTimers();
    const { onSimulate } = renderPanel(runWith());

    await userEvent.click(
      screen.getByRole('button', { name: /Enviar callback manual de Relatório/ }),
    );
    expect(screen.getByText(/consome o token de verdade/)).toBeTruthy();
    expect(onSimulate).not.toHaveBeenCalled();

    await userEvent.click(screen.getByRole('button', { name: /Enviar callback$/ }));

    expect(onSimulate).toHaveBeenCalledWith('s1', expect.stringContaining('"status": "ok"'));
  });

  it('cancelar o diálogo não envia nada', async () => {
    vi.useRealTimers();
    const { onSimulate } = renderPanel(runWith());

    await userEvent.click(
      screen.getByRole('button', { name: /Enviar callback manual de Relatório/ }),
    );
    await userEvent.click(screen.getByRole('button', { name: 'Cancelar' }));

    expect(onSimulate).not.toHaveBeenCalled();
    expect(screen.queryByRole('dialog')).toBeNull();
  });

  it('quando o callback chega a tela mostra o recebimento sem os botões de ação', () => {
    renderPanel(
      runWith({
        state: 'Queued',
        waitReason: null,
        callbackWaits: [wait({ status: 'Consumed', consumedAtUtc: '2026-12-22T10:30:00Z' })],
      }),
    );

    expect(screen.getByText('chamada recebida')).toBeTruthy();
    expect(screen.queryByRole('button', { name: /Prorrogar/ })).toBeNull();
    expect(screen.queryByRole('button', { name: /callback manual/ })).toBeNull();
  });

  it('o callback manual aparece com o usuário que o enviou', () => {
    renderPanel(
      runWith({
        state: 'Queued',
        waitReason: null,
        callbackWaits: [
          wait({
            status: 'Consumed',
            consumedAtUtc: '2026-12-22T10:30:00Z',
            receivedManually: true,
            receivedBy: 'usuário local',
          }),
        ],
      }),
    );

    expect(screen.getByText('enviado manualmente por usuário local')).toBeTruthy();
  });

  it('espera vencida mostra o prazo esgotado', () => {
    renderPanel(
      runWith({ state: 'Expired', waitReason: null, callbackWaits: [wait({ status: 'Expired' })] }),
    );

    expect(screen.getByText('prazo esgotado')).toBeTruthy();
    expect(screen.getByText(/sem chamada/)).toBeTruthy();
  });

  it('cada item de uma repetição tem a própria espera', () => {
    renderPanel(
      runWith({
        callbackWaits: [
          wait({
            id: 'w1',
            stepRunId: 's1',
            itemIndex: 0,
            status: 'Consumed',
            consumedAtUtc: '2026-12-22T09:00:00Z',
          }),
          wait({ id: 'w2', stepRunId: 's2', itemIndex: 1 }),
        ],
      }),
    );

    expect(screen.getByLabelText('Callback de Relatório · item 1')).toBeTruthy();
    expect(screen.getByLabelText('Callback de Relatório · item 2')).toBeTruthy();
  });

  it('sem espera de callback não renderiza nada', () => {
    const { container } = render(
      <ToastProvider>
        <CallbackPanel
          run={runWith({ callbackWaits: [] })}
          stepNames={names}
          onExtend={vi.fn()}
          onSimulate={vi.fn()}
        />
      </ToastProvider>,
    );

    expect(container.textContent).toBe('');
  });
});
