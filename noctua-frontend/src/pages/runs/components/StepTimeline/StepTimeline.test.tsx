import { render, screen } from '@testing-library/react';
import userEvent from '@testing-library/user-event';
import { MemoryRouter } from 'react-router-dom';
import { describe, expect, it, vi } from 'vitest';
import type { RunResponse, StepRunResponse } from '../../../../types/run';
import { StepTimelineSimple } from '../StepTimelineSimple/StepTimelineSimple';
import { StepTimeline } from './StepTimeline';

const step = (patch: Partial<StepRunResponse>): StepRunResponse => ({
  id: 's1',
  stepId: 'x',
  stepKey: 'pesquisa',
  itemIndex: null,
  attempt: 1,
  state: 'Succeeded',
  startedAtUtc: '2026-12-22T10:00:00Z',
  finishedAtUtc: '2026-12-22T10:01:00Z',
  output: { summary: 'ok', fieldsJson: '{}' },
  failure: null,
  details: null,
  reusedFromRunId: null,
  ...patch,
});

const RUN = {
  evaluations: [],
  steps: [
    step({ id: 's1', stepKey: 'pesquisa', state: 'Reused', reusedFromRunId: 'original-1' }),
    step({
      id: 's2',
      stepKey: 'plano',
      state: 'Failed',
      failure: { kind: 'Configuration', message: 'quebrou', retryAfterUtc: null, retryLimit: null },
      output: null,
    }),
    step({
      id: 's3',
      stepKey: 'plano',
      attempt: 2,
      state: 'Failed',
      failure: {
        kind: 'Configuration',
        message: 'quebrou de novo',
        retryAfterUtc: null,
        retryLimit: null,
      },
      output: null,
    }),
  ],
} as unknown as RunResponse;

const NAMES = { pesquisa: 'Pesquisa', plano: 'Plano' };

describe.each([
  ['detalhada', StepTimeline],
  ['simples', StepTimelineSimple],
])('linha do tempo %s', (_name, Timeline) => {
  function setup(
    onResume?: (key: string) => void,
    resumable: ReadonlySet<string> = new Set(['pesquisa', 'plano']),
  ) {
    render(
      <MemoryRouter>
        <Timeline run={RUN} stepNames={NAMES} onResume={onResume} resumable={resumable} />
      </MemoryRouter>,
    );
  }

  it('oferece "Reexecutar daqui" uma vez por etapa, mesmo com tentativas', async () => {
    const onResume = vi.fn();
    setup(onResume);
    // Na versão simples só as etapas abertas mostram o botão: a reaproveitada abre com um clique.
    if (_name === 'simples')
      await userEvent.click(screen.getByRole('button', { name: /Pesquisa/ }));

    const buttons = screen.getAllByRole('button', { name: /Reexecutar daqui/ });
    expect(buttons).toHaveLength(2);

    await userEvent.click(buttons[1]);
    expect(onResume).toHaveBeenCalledWith('plano');
  });

  it('desabilita o botão da etapa que não pode ser ponto de partida', async () => {
    setup(vi.fn(), new Set(['pesquisa']));
    if (_name === 'simples')
      await userEvent.click(screen.getByRole('button', { name: /Pesquisa/ }));

    const [pesquisa, plano] = screen.getAllByRole('button', {
      name: /Reexecutar daqui/,
    }) as HTMLButtonElement[];
    expect(pesquisa.disabled).toBe(false);
    expect(plano.disabled).toBe(true);
  });

  it('sem "onResume" (execução em andamento) não mostra o botão', () => {
    setup(undefined);
    expect(screen.queryByRole('button', { name: /Reexecutar daqui/ })).toBeNull();
  });

  it('indica a etapa reaproveitada com o link para a execução original', async () => {
    setup(undefined);
    if (_name === 'simples')
      await userEvent.click(screen.getByRole('button', { name: /Pesquisa/ }));

    const link = screen.getByRole('link', { name: 'execução original' });
    expect(link.getAttribute('href')).toBe('/runs/original-1');
    expect(screen.getByText(/sem chamar o/)).toBeTruthy();
  });
});
