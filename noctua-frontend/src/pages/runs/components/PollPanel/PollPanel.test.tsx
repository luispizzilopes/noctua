import { act, render, screen, within } from '@testing-library/react';
import userEvent from '@testing-library/user-event';
import { afterEach, beforeEach, describe, expect, it, vi } from 'vitest';
import type {
  PollAttemptResponse,
  PollStateResponse,
  RunResponse,
  StepRunResponse,
} from '../../../../types/run';
import { formatCountdown, PollPanel } from './PollPanel';

const NOW = new Date('2026-12-22T10:00:00Z');

const attempt = (
  number: number,
  patch: Partial<PollAttemptResponse> = {},
): PollAttemptResponse => ({
  id: `a${number}`,
  stepRunId: 's1',
  number,
  startedAtUtc: '2026-12-22T09:59:00Z',
  durationMs: 40,
  httpStatus: 200,
  result: 'NoDecision',
  manual: false,
  manualBy: null,
  summary: '200: {"status":"running"}',
  ...patch,
});

const poll = (patch: Partial<PollStateResponse> = {}): PollStateResponse => ({
  phase: 'Polling',
  attempts: 2,
  consecutiveFailures: 0,
  deadlineAtUtc: '2026-12-22T11:00:00Z',
  nextPollAtUtc: '2026-12-22T10:00:37Z',
  lastPollEndedAtUtc: '2026-12-22T10:00:00Z',
  inFlight: false,
  attemptsPruned: 0,
  ...patch,
});

const step = (patch: Partial<StepRunResponse> = {}): StepRunResponse =>
  ({
    id: 's1',
    stepId: 'x',
    stepKey: 'espera',
    itemIndex: null,
    attempt: 1,
    state: 'Running',
    startedAtUtc: '2026-12-22T09:00:00Z',
    finishedAtUtc: null,
    output: null,
    failure: null,
    details: null,
    reusedFromRunId: null,
    poll: poll(),
    ...patch,
  }) as StepRunResponse;

const runWith = (patch: Partial<RunResponse> = {}): RunResponse =>
  ({
    state: 'Waiting',
    waitReason: 'Polling',
    steps: [step()],
    pollAttempts: [attempt(1), attempt(2)],
    ...patch,
  }) as RunResponse;

const names = { espera: 'Relatório' };

describe('PollPanel', () => {
  beforeEach(() => {
    vi.useFakeTimers();
    vi.setSystemTime(NOW);
  });
  afterEach(() => vi.useRealTimers());

  it('mostra o motivo "consultando", a próxima consulta com contagem regressiva e o prazo restante', async () => {
    render(<PollPanel run={runWith()} stepNames={names} onPollNow={vi.fn()} />);

    expect(screen.getByText('Aguardando · consultando')).toBeTruthy();
    expect(screen.getByText(/em 00:37/)).toBeTruthy();
    expect(screen.getByText('1:00:00')).toBeTruthy();

    await act(async () => {
      vi.advanceTimersByTime(10_000);
    });

    expect(screen.getByText(/em 00:27/)).toBeTruthy();
    expect(screen.getByText('59:50')).toBeTruthy();
  });

  it('lista as consultas feitas e uma nova linha aparece quando a execução chega atualizada', () => {
    const { rerender } = render(
      <PollPanel run={runWith()} stepNames={names} onPollNow={vi.fn()} />,
    );
    const list = screen.getByRole('list', { name: 'Lista de consultas de Relatório' });
    expect(within(list).getAllByRole('listitem')).toHaveLength(2);

    rerender(
      <PollPanel
        run={runWith({ pollAttempts: [attempt(1), attempt(2), attempt(3, { manual: true })] })}
        stepNames={names}
        onPollNow={vi.fn()}
      />,
    );

    expect(within(list).getAllByRole('listitem')).toHaveLength(3);
    expect(screen.getByText('manual')).toBeTruthy();
  });

  it('com mais de 50 consultas mostra o contador das anteriores', () => {
    const step120 = step({ poll: poll({ attempts: 120, attemptsPruned: 70 }) });
    render(
      <PollPanel
        run={runWith({ steps: [step120], pollAttempts: [attempt(71), attempt(72)] })}
        stepNames={names}
        onPollNow={vi.fn()}
      />,
    );

    expect(screen.getByText('70 consultas anteriores')).toBeTruthy();
  });

  it('"Consultar agora" pede a consulta da etapa e fica desabilitado com consulta em andamento', async () => {
    vi.useRealTimers();
    const onPollNow = vi.fn();
    const { rerender } = render(
      <PollPanel run={runWith()} stepNames={names} onPollNow={onPollNow} />,
    );

    await userEvent.click(screen.getByRole('button', { name: /Consultar agora/ }));
    expect(onPollNow).toHaveBeenCalledWith('s1');

    rerender(
      <PollPanel
        run={runWith({ steps: [step({ poll: poll({ inFlight: true }) })] })}
        stepNames={names}
        onPollNow={onPollNow}
      />,
    );
    expect(
      (screen.getByRole('button', { name: /Consultar agora/ }) as HTMLButtonElement).disabled,
    ).toBe(true);
    expect(screen.getByText('em andamento…')).toBeTruthy();
  });

  it('mostra o erro devolvido pela API ao consultar agora', () => {
    render(
      <PollPanel
        run={runWith()}
        stepNames={names}
        onPollNow={vi.fn()}
        error="A última consulta terminou há menos de 5 segundos."
      />,
    );

    expect(screen.getByRole('alert').textContent).toContain('menos de 5 segundos');
  });

  it('sem polling na execução não mostra nada, e depois de terminar não oferece "Consultar agora"', () => {
    const { container, rerender } = render(
      <PollPanel
        run={runWith({ steps: [step({ poll: null })] })}
        stepNames={names}
        onPollNow={vi.fn()}
      />,
    );
    expect(container.textContent).toBe('');

    rerender(
      <PollPanel
        run={runWith({
          state: 'Completed',
          waitReason: null,
          steps: [step({ state: 'Succeeded' })],
        })}
        stepNames={names}
        onPollNow={vi.fn()}
      />,
    );
    expect(screen.queryByRole('button', { name: /Consultar agora/ })).toBeNull();
    expect(screen.getByText('2 consulta(s)')).toBeTruthy();
  });
});

describe('formatCountdown', () => {
  it('formata mm:ss, h:mm:ss e não passa de zero', () => {
    expect(formatCountdown(37_000)).toBe('00:37');
    expect(formatCountdown(61_000)).toBe('01:01');
    expect(formatCountdown(3_723_000)).toBe('1:02:03');
    expect(formatCountdown(-5_000)).toBe('00:00');
  });
});
