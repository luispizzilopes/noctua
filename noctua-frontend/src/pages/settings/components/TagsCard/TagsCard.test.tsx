import { render, screen, within } from '@testing-library/react';
import userEvent from '@testing-library/user-event';
import { beforeEach, describe, expect, it, vi } from 'vitest';
import { ToastProvider } from '../../../../components/common';
import type { TagResponse } from '../../../../services/organization/organizationService';
import { TagsCard } from './TagsCard';

const state = vi.hoisted(() => ({
  tags: [] as TagResponse[],
  update: vi.fn(),
  merge: vi.fn(),
  reload: vi.fn(),
}));

vi.mock('../../../../hooks/useOrganization', () => ({
  useTags: () => ({ tags: state.tags, loading: false, error: null, reload: state.reload }),
  useTagActions: () => ({
    update: {
      execute: state.update,
      loading: false,
      error: null,
      errors: [],
      reset: vi.fn(),
      getErrors: () => ['Já existe uma etiqueta equivalente.'],
    },
    merge: {
      execute: state.merge,
      loading: false,
      error: null,
      errors: [],
      reset: vi.fn(),
      getErrors: () => ['Etiqueta não encontrada.'],
    },
  }),
}));

function renderCard() {
  render(
    <ToastProvider>
      <TagsCard />
    </ToastProvider>,
  );
}

describe('TagsCard', () => {
  beforeEach(() => {
    state.update = vi.fn();
    state.merge = vi.fn();
    state.reload = vi.fn();
    state.tags = [
      { id: 't1', name: 'financas', color: null, automationCount: 2 },
      { id: 't2', name: 'finanças', color: '#3A7BD5', automationCount: 1 },
    ];
  });

  it('lista as etiquetas com a quantidade de automações', () => {
    renderCard();
    expect(screen.getByText('financas')).toBeTruthy();
    expect(screen.getByText('2 automações')).toBeTruthy();
    expect(screen.getByText('1 automação')).toBeTruthy();
  });

  it('renomeia e recarrega a lista', async () => {
    state.update.mockResolvedValue({ id: 't1' });
    renderCard();
    await userEvent.click(screen.getByRole('button', { name: 'Renomear financas' }));
    const input = screen.getByRole('textbox', { name: 'Novo nome de financas' });
    await userEvent.clear(input);
    await userEvent.type(input, 'Finanças pessoais{Enter}');

    expect(state.update).toHaveBeenCalledWith('t1', { name: 'Finanças pessoais' });
    expect(state.reload).toHaveBeenCalled();
  });

  it('mostra o erro da API quando o nome colide com outra etiqueta', async () => {
    state.update.mockResolvedValue(null);
    renderCard();
    await userEvent.click(screen.getByRole('button', { name: 'Renomear financas' }));
    await userEvent.type(screen.getByRole('textbox', { name: 'Novo nome de financas' }), '{Enter}');

    expect(await screen.findByText('Já existe uma etiqueta equivalente.')).toBeTruthy();
  });

  it('mescla na etiqueta escolhida', async () => {
    state.merge.mockResolvedValue({ id: 't2', name: 'finanças' });
    renderCard();
    await userEvent.click(screen.getByRole('button', { name: 'Mesclar financas' }));
    await userEvent.click(screen.getByRole('combobox', { name: 'Etiqueta de destino' }));
    await userEvent.click(screen.getByRole('option', { name: 'finanças' }));
    await userEvent.click(screen.getByRole('button', { name: /^Mesclar$/ }));

    expect(state.merge).toHaveBeenCalledWith('t1', 't2');
    expect(state.reload).toHaveBeenCalled();
  });

  it('remove a cor', async () => {
    state.update.mockResolvedValue({ id: 't2' });
    renderCard();
    await userEvent.click(screen.getByRole('button', { name: 'Remover a cor de finanças' }));

    expect(state.update).toHaveBeenCalledWith('t2', { color: '' });
  });

  it('com poucas etiquetas não há o que mesclar', () => {
    state.tags = [state.tags[0]];
    renderCard();
    expect(
      (screen.getByRole('button', { name: 'Mesclar financas' }) as HTMLButtonElement).disabled,
    ).toBe(true);
    expect(within(document.body).queryByRole('combobox')).toBeNull();
  });
});
