import { render, screen } from '@testing-library/react';
import userEvent from '@testing-library/user-event';
import { MemoryRouter } from 'react-router-dom';
import { beforeEach, describe, expect, it, vi } from 'vitest';
import {
  emptyHttp,
  emptyPolling,
  type StepDocument,
  type StepPolling,
} from '../../../../../types/automation';
import { describeTotalDeadline, StepPollingForm } from './StepPollingForm';
import { StepPanel } from './StepPanel';

const state = vi.hoisted(() => ({ hosts: [] as string[] }));

vi.mock('../../../../../hooks/useSecrets', () => ({
  useSecrets: () => ({ secrets: [], loading: false, error: null, reload: vi.fn() }),
}));

vi.mock('../../../../../hooks/useSettings', () => ({
  useHttpHosts: () => ({ hosts: state.hosts, loading: false, error: null }),
}));

vi.mock('../../../../../hooks/useHttpStep', () => ({
  useHttpPreview: () => ({
    execute: vi.fn(),
    loading: false,
    error: null,
    errors: [],
    getErrors: () => [],
    reset: vi.fn(),
  }),
}));

vi.mock('../../../../../hooks/useWorkspaces', () => ({
  useWorkspaceMutations: () => ({
    create: { execute: vi.fn(), loading: false, error: null, reset: vi.fn() },
  }),
}));

const polling = (patch: Partial<StepPolling> = {}): StepPolling => ({
  ...emptyPolling(),
  poll: { ...emptyHttp(), url: 'https://api.exemplo.com/jobs/1' },
  ...patch,
});

const stepWith = (
  patch: Partial<StepDocument> = {},
  pollingPatch: Partial<StepPolling> = {},
): StepDocument => ({
  key: 'espera',
  name: 'Espera',
  instruction: '',
  actionType: 'HttpPolling',
  polling: polling(pollingPatch),
  ...patch,
});

function renderForm(step: StepDocument, errors?: Record<string, string>) {
  const onChange = vi.fn();
  render(
    <MemoryRouter>
      <StepPollingForm
        step={step}
        steps={[step]}
        variables={[]}
        errors={errors}
        maxRepeatItems={step.repeat?.maxItems ?? undefined}
        onChange={onChange}
      />
    </MemoryRouter>,
  );
  return onChange;
}

const lastPolling = (onChange: ReturnType<typeof vi.fn>): StepPolling =>
  onChange.mock.lastCall![0].polling;

describe('StepPollingForm', () => {
  beforeEach(() => {
    state.hosts = [];
  });

  it('mostra as duas requisições, as condições e os limites, sem modelo nem permissões', () => {
    renderForm(stepWith({}, { initial: { ...emptyHttp(), url: 'https://api.exemplo.com/jobs' } }));

    expect(screen.getByText('Requisição inicial')).toBeTruthy();
    expect(screen.getByText('Consulta')).toBeTruthy();
    expect(screen.getByText(/Condições de sucesso/)).toBeTruthy();
    expect(screen.getByText(/Condições de falha/)).toBeTruthy();
    expect((screen.getByRole('spinbutton', { name: /^Intervalo/ }) as HTMLInputElement).value).toBe(
      '30',
    );
    expect(
      (screen.getByRole('spinbutton', { name: /^Prazo total/ }) as HTMLInputElement).value,
    ).toBe('60');
    expect(
      (screen.getByRole('spinbutton', { name: /^Máximo de consultas/ }) as HTMLInputElement).value,
    ).toBe('200');
    expect(
      (
        screen.getByRole('spinbutton', {
          name: /^Falhas consecutivas toleradas/,
        }) as HTMLInputElement
      ).value,
    ).toBe('5');
    expect(screen.queryByText('Perfil de modelo')).toBeNull();
    expect(screen.queryByRole('button', { name: /Testar requisição/ })).toBeNull();
  });

  it('cria uma etapa completa: inicial, consulta, condições e limites', async () => {
    const onChange = renderForm(stepWith());

    await userEvent.click(screen.getByRole('switch', { name: 'Requisição inicial' }));
    expect(lastPolling(onChange).initial).toEqual(emptyHttp());

    await userEvent.click(screen.getAllByRole('button', { name: /Adicionar condição/ })[0]);
    expect(lastPolling(onChange).success).toHaveLength(1);
    expect(lastPolling(onChange).success[0]).toMatchObject({ kind: 'Field', operator: 'Equals' });
  });

  it('mostra o erro de intervalo de 2 s e o de prazo de 10 dias já no campo', async () => {
    renderForm(stepWith({}, { intervalSeconds: 2, deadlineMinutes: 10 * 24 * 60 }));

    expect(screen.getByText('O intervalo mínimo é de 5 segundos.')).toBeTruthy();
    expect(screen.getByText('O prazo máximo é de 7 dias.')).toBeTruthy();
  });

  it('o erro devolvido pela API aparece no campo, sem perder o intervalo digitado', () => {
    renderForm(stepWith({}, { intervalSeconds: 2 }), {
      'polling.intervalSeconds': 'O intervalo mínimo é de 5 segundos.',
    });

    expect(screen.getAllByText('O intervalo mínimo é de 5 segundos.').length).toBeGreaterThan(0);
    expect((screen.getByRole('spinbutton', { name: /^Intervalo/ }) as HTMLInputElement).value).toBe(
      '2',
    );
  });

  it('erros das condições e da requisição aparecem junto da lista', () => {
    renderForm(stepWith(), {
      'polling.success[0]': 'O polling aceita condições só sobre o status e os campos da resposta.',
      polling: 'Erro geral da etapa.',
    });

    expect(screen.getByText('Erro geral da etapa.')).toBeTruthy();
  });

  it('com requisição inicial, sugere os campos dela e insere o marcador na URL da consulta', async () => {
    const onChange = renderForm(
      stepWith({}, { initial: { ...emptyHttp(), url: 'https://api.exemplo.com/jobs' } }),
    );

    await userEvent.click(
      screen.getByRole('button', { name: 'Inserir {requisicao.corpo.campo} na URL da consulta' }),
    );

    expect(lastPolling(onChange).poll.url).toBe(
      'https://api.exemplo.com/jobs/1{requisicao.corpo.campo}',
    );
  });

  it('avisa quando a consulta usa {requisicao.*} e não há requisição inicial', () => {
    renderForm(
      stepWith(
        {},
        { poll: { ...emptyHttp(), url: 'https://api.exemplo.com/jobs/{requisicao.corpo.id}' } },
      ),
    );

    expect(
      screen.getByText(/A consulta usa \{requisicao\.\*\} sem requisição inicial/),
    ).toBeTruthy();
  });

  it('em repetição mostra o prazo total máximo (itens × prazo)', () => {
    renderForm(
      stepWith(
        { repeat: { sourceStepKey: 'lista', field: 'ids', maxItems: 5 } },
        { deadlineMinutes: 60 },
      ),
    );

    expect(screen.getByText(/até 5 itens .* até 5 h \(itens × prazo\)/)).toBeTruthy();
  });

  it('descreve o prazo total em dias, horas e minutos', () => {
    expect(describeTotalDeadline(60, 5)).toBe('5 h');
    expect(describeTotalDeadline(90, 1)).toBe('1 h 30 min');
    expect(describeTotalDeadline(24 * 60, 3)).toBe('3 dias');
    expect(describeTotalDeadline(0, 3)).toBe('0 min');
  });
});

describe('StepPanel com polling', () => {
  it('ao escolher o tipo HTTP com polling nasce o formulário de polling e some o do Claude', async () => {
    const onChange = vi.fn();
    const step: StepDocument = { key: 'a', name: 'A', instruction: 'x', actionType: 'Free' };
    render(
      <MemoryRouter>
        <StepPanel
          step={step}
          steps={[step]}
          profiles={[]}
          workspaces={[]}
          destinations={[]}
          isStart
          variables={[]}
          onWorkspacesChanged={vi.fn()}
          onChange={onChange}
          onRename={vi.fn()}
          onRemove={vi.fn()}
        />
      </MemoryRouter>,
    );

    await userEvent.click(screen.getByRole('combobox', { name: /Tipo de ação/ }));
    await userEvent.click(screen.getByRole('option', { name: 'HTTP com polling' }));

    expect(onChange).toHaveBeenCalledWith(
      expect.objectContaining({ actionType: 'HttpPolling', polling: emptyPolling(), http: null }),
    );
  });
});
