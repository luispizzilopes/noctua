import { render, screen } from '@testing-library/react';
import userEvent from '@testing-library/user-event';
import { describe, expect, it, vi } from 'vitest';
import type { ResumeStepOption } from '../../../../types/run';
import { ResumeDialog } from './ResumeDialog';

const OPTION: ResumeStepOption = {
  stepKey: 'plano',
  stepName: 'Plano',
  state: 'Succeeded',
  insideRepeat: false,
  startStepKey: 'plano',
  startStepName: 'Plano',
  reusedStepKeys: ['pesquisa'],
  reusedOutputsAtUtc: '2026-12-22T10:00:00Z',
  effects: [],
};

const NAMES = { pesquisa: 'Pesquisa', plano: 'Plano', implementar: 'Implementar' };

function setup(patch: Partial<ResumeStepOption> = {}, error: string | null = null) {
  const onConfirm = vi.fn();
  const onClose = vi.fn();
  render(
    <ResumeDialog
      option={{ ...OPTION, ...patch }}
      stepNames={NAMES}
      variables={[{ name: 'tema', defaultValue: 'saude' }, { name: 'nivel' }]}
      current={{ tema: 'financas' }}
      loading={false}
      error={error}
      onConfirm={onConfirm}
      onClose={onClose}
    />,
  );
  return { onConfirm, onClose };
}

describe('ResumeDialog', () => {
  it('diz o que fica reaproveitado e que não gasta uso', () => {
    setup();

    expect(screen.getByRole('dialog', { name: 'Reexecutar a partir de "Plano"' })).toBeTruthy();
    expect(screen.getByText('Pesquisa')).toBeTruthy();
    expect(screen.getByText(/sem gastar uso/)).toBeTruthy();
    expect(screen.getByText(/podem estar desatualizadas/)).toBeTruthy();
  });

  it('retomar do início não reaproveita nada', () => {
    setup({
      reusedStepKeys: [],
      reusedOutputsAtUtc: null,
      stepKey: 'pesquisa',
      stepName: 'Pesquisa',
    });
    expect(screen.getByText(/Nada: a nova execução recomeça do início/)).toBeTruthy();
  });

  it('lista o que já aconteceu fora do Noctua e avisa que nada é desfeito', () => {
    setup({
      effects: [
        {
          stepKey: 'plano',
          stepName: 'Plano',
          kind: 'pull-request',
          value: 'https://github.com/acme/kerdos/pull/42',
        },
        { stepKey: 'plano', stepName: 'Plano', kind: 'branch', value: 'noctua/kerdos/2026-12-22' },
      ],
    });

    expect(
      screen.getByText(/PR aberto: https:\/\/github.com\/acme\/kerdos\/pull\/42/),
    ).toBeTruthy();
    expect(screen.getByText(/Branch criada: noctua\/kerdos\/2026-12-22/)).toBeTruthy();
    expect(screen.getByText(/Nada disso é desfeito/)).toBeTruthy();
    expect(screen.getByText(/branch base atual/)).toBeTruthy();
  });

  it('sem efeito externo, não mostra o aviso', () => {
    setup();
    expect(screen.queryByText(/Nada disso é desfeito/)).toBeNull();
  });

  it('avisa que dentro de uma repetição a execução começa no início do bloco', () => {
    setup({
      stepKey: 'abrir_pr',
      stepName: 'Abrir PR',
      insideRepeat: true,
      startStepKey: 'implementar',
      startStepName: 'Implementar',
    });

    expect(screen.getByText(/dentro de uma repetição por item/)).toBeTruthy();
    expect(screen.getByText(/repete todos os itens/)).toBeTruthy();
  });

  it('confirma só com o que mudou: instrução e variáveis alteradas', async () => {
    const { onConfirm } = setup();

    await userEvent.type(
      screen.getByLabelText(/Instrução de "Plano"/),
      '  foque em acessibilidade  ',
    );
    const tema = screen.getByLabelText('tema');
    await userEvent.clear(tema);
    await userEvent.type(tema, 'saude');
    await userEvent.click(screen.getByRole('button', { name: 'Reexecutar daqui' }));

    expect(onConfirm).toHaveBeenCalledWith({
      fromStepKey: 'plano',
      instructionOverride: 'foque em acessibilidade',
      variableOverrides: { tema: 'saude' },
    });
  });

  it('sem ajustes, não manda instrução nem variáveis', async () => {
    const { onConfirm } = setup();

    await userEvent.click(screen.getByRole('button', { name: 'Reexecutar daqui' }));

    expect(onConfirm).toHaveBeenCalledWith({
      fromStepKey: 'plano',
      instructionOverride: undefined,
      variableOverrides: undefined,
    });
  });

  it('mostra o erro da API e fecha ao cancelar', async () => {
    const { onClose } = setup({}, 'A etapa "plano" não faz parte do caminho.');

    expect(screen.getByText('A etapa "plano" não faz parte do caminho.')).toBeTruthy();
    await userEvent.click(screen.getByRole('button', { name: 'Cancelar' }));
    expect(onClose).toHaveBeenCalled();
  });
});
