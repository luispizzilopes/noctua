import { render, screen, waitFor, within } from '@testing-library/react';
import userEvent from '@testing-library/user-event';
import { MemoryRouter } from 'react-router-dom';
import { beforeEach, describe, expect, it, vi } from 'vitest';
import type { StepDocument } from '../../../../../types/automation';
import { StepPanel } from './StepPanel';

const state = vi.hoisted(() => ({ create: vi.fn() }));

vi.mock('../../../../../hooks/useWorkspaces', () => {
  const mutation = (execute: unknown) => ({
    execute,
    loading: false,
    error: null,
    errors: [],
    getErrors: () => [],
    reset: vi.fn(),
  });
  return {
    useWorkspaceMutations: () => ({ create: mutation(state.create) }),
    useWorkspacePicker: () => ({
      pick: mutation(vi.fn()),
      inspect: mutation(vi.fn().mockResolvedValue(null)),
    }),
  };
});

const step: StepDocument = {
  key: 'pesquisa',
  name: 'Pesquisa',
  instruction: 'Pesquise.',
  actionType: 'Free',
  workspaceId: null,
};

function renderPanel() {
  const onChange = vi.fn();
  const onWorkspacesChanged = vi.fn();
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
        onWorkspacesChanged={onWorkspacesChanged}
        onChange={onChange}
        onRename={vi.fn()}
        onRemove={vi.fn()}
      />
    </MemoryRouter>,
  );
  return { onChange, onWorkspacesChanged };
}

const dialog = () => screen.getByRole('dialog', { name: 'Novo espaço de trabalho' });

describe('StepPanel: importar espaço de trabalho', () => {
  beforeEach(() => state.create.mockReset());

  it('abre o formulário de espaço de trabalho sem sair do fluxo', async () => {
    renderPanel();

    await userEvent.click(screen.getByRole('button', { name: /Importar pasta/ }));

    expect(screen.getByRole('dialog', { name: 'Novo espaço de trabalho' })).toBeTruthy();
  });

  it('cadastra o espaço, recarrega a lista e já o escolhe na etapa', async () => {
    state.create.mockResolvedValue({ id: 'ws-novo', name: 'Kerdos' });
    const { onChange, onWorkspacesChanged } = renderPanel();

    await userEvent.click(screen.getByRole('button', { name: /Importar pasta/ }));
    await userEvent.type(within(dialog()).getByRole('textbox', { name: /^Nome/ }), 'Kerdos');
    await userEvent.type(
      within(dialog()).getByRole('textbox', { name: /^Pasta/ }),
      '/projetos/kerdos',
    );
    await userEvent.click(within(dialog()).getByRole('button', { name: 'Salvar' }));

    await waitFor(() => expect(onChange).toHaveBeenCalledWith({ workspaceId: 'ws-novo' }));
    expect(state.create).toHaveBeenCalledWith(
      expect.objectContaining({ name: 'Kerdos', path: '/projetos/kerdos' }),
    );
    expect(onWorkspacesChanged).toHaveBeenCalledTimes(1);
    expect(screen.queryByRole('dialog', { name: 'Novo espaço de trabalho' })).toBeNull();
  });

  it('se o cadastro falhar, mantém o formulário aberto e não escolhe nada', async () => {
    state.create.mockResolvedValue(null);
    const { onChange, onWorkspacesChanged } = renderPanel();

    await userEvent.click(screen.getByRole('button', { name: /Importar pasta/ }));
    await userEvent.type(within(dialog()).getByRole('textbox', { name: /^Nome/ }), 'Kerdos');
    await userEvent.type(within(dialog()).getByRole('textbox', { name: /^Pasta/ }), '/etc');
    await userEvent.click(within(dialog()).getByRole('button', { name: 'Salvar' }));

    await waitFor(() => expect(state.create).toHaveBeenCalled());
    expect(onChange).not.toHaveBeenCalled();
    expect(onWorkspacesChanged).not.toHaveBeenCalled();
    expect(screen.getByRole('dialog', { name: 'Novo espaço de trabalho' })).toBeTruthy();
  });
});
