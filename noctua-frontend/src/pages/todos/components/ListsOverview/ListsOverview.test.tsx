import { render, screen } from '@testing-library/react';
import userEvent from '@testing-library/user-event';
import { describe, expect, it, vi } from 'vitest';
import { ListsOverview } from './ListsOverview';

const list = (id: string, name: string) => ({
  id,
  name,
  createdAtUtc: '2026-12-01T10:00:00Z',
  updatedAtUtc: '2026-12-21T10:00:00Z',
});

describe('ListsOverview', () => {
  it('mostra o progresso e as próximas tarefas de cada lista', () => {
    render(
      <ListsOverview
        lists={[list('a', 'Compras'), list('b', 'Concluídas')]}
        summaries={{
          a: { done: 1, total: 5, next: ['Leite', 'Pão', 'Café'] },
          b: { done: 2, total: 2, next: [] },
        }}
        onOpen={vi.fn()}
        onCreate={vi.fn()}
      />,
    );

    expect(screen.getByText('4 pendentes · 1 concluída')).toBeTruthy();
    expect(screen.getByText('Leite')).toBeTruthy();
    expect(screen.getByText('+1 na lista')).toBeTruthy();
    expect(screen.getByRole('img', { name: '20% concluído' })).toBeTruthy();
    expect(screen.getByText('Tudo concluído')).toBeTruthy();
  });

  it('abre a lista ao clicar no cartão e cria uma nova pelo último cartão', async () => {
    const onOpen = vi.fn();
    const onCreate = vi.fn();
    render(
      <ListsOverview
        lists={[list('a', 'Compras')]}
        summaries={{ a: { done: 0, total: 0, next: [] } }}
        onOpen={onOpen}
        onCreate={onCreate}
      />,
    );

    expect(screen.getByText('Nenhuma tarefa')).toBeTruthy();
    await userEvent.click(screen.getByRole('button', { name: 'Compras' }));
    expect(onOpen).toHaveBeenCalledWith(expect.objectContaining({ id: 'a' }));
    await userEvent.click(screen.getByRole('button', { name: /Nova lista/ }));
    expect(onCreate).toHaveBeenCalled();
  });
});
