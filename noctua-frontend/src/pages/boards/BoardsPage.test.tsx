import { render, screen } from '@testing-library/react';
import { MemoryRouter, Route, Routes } from 'react-router-dom';
import { describe, expect, it, vi } from 'vitest';
import { ToastProvider } from '../../components/common';
import { BoardsPage } from './BoardsPage';

const state = vi.hoisted(() => ({ loading: true }));

vi.mock('../../hooks/useBoards', () => ({
  useBoards: () => ({
    boards: state.loading
      ? []
      : [
          {
            id: 'b1',
            name: 'Quadro',
            columns: [{ id: 'c1', name: 'Para revisar', position: 0 }],
            updatedAtUtc: '2026-12-21T10:00:00Z',
          },
        ],
    loading: state.loading,
    reload: vi.fn(),
    refresh: vi.fn(),
  }),
}));

vi.mock('../../hooks/useBoardSummaries', () => ({
  useBoardSummaries: () => ({ b1: { total: 3, byColumn: { c1: 3 } } }),
}));

vi.mock('../../hooks/useBoard', () => {
  const mutation = () => ({
    execute: vi.fn(),
    loading: false,
    error: null,
    errors: [],
    getErrors: () => [],
    reset: vi.fn(),
  });
  return {
    useBoard: () => ({
      board: state.loading
        ? null
        : {
            id: 'b1',
            name: 'Quadro',
            columns: [{ id: 'c1', name: 'Para revisar', position: 0 }],
            createdAtUtc: '',
            updatedAtUtc: '',
          },
      cards: [],
      setCards: vi.fn(),
      loading: state.loading,
      error: null,
      reload: vi.fn(),
      refreshBoard: vi.fn(),
      refreshCards: vi.fn(),
    }),
    useBoardMutations: () => ({
      create: mutation(),
      rename: mutation(),
      remove: mutation(),
      addColumn: mutation(),
      renameColumn: mutation(),
      reorderColumns: mutation(),
      removeColumn: mutation(),
      createCard: mutation(),
      updateCard: mutation(),
      moveCard: mutation(),
      archiveCard: mutation(),
      removeCard: mutation(),
    }),
  };
});

function tree(path = '/boards/b1') {
  return (
    <ToastProvider>
      <MemoryRouter initialEntries={[path]}>
        <Routes>
          <Route path="/boards/:id?" element={<BoardsPage />} />
        </Routes>
      </MemoryRouter>
    </ToastProvider>
  );
}

describe('BoardsPage', () => {
  it('passa de carregando para carregado sem quebrar a ordem dos hooks', () => {
    state.loading = true;
    const { rerender } = render(tree());
    expect(screen.getByRole('status', { name: 'Carregando' })).toBeTruthy();

    state.loading = false;
    rerender(tree());

    expect(screen.getByLabelText('Coluna Para revisar')).toBeTruthy();
  });

  it('sem quadro na rota mostra todos os quadros, com os cartões contados, em vez de abrir o primeiro', () => {
    state.loading = false;
    render(tree('/boards'));

    expect(screen.getByRole('button', { name: 'Quadro' })).toBeTruthy();
    expect(screen.getByText('1 coluna · 3 cartões')).toBeTruthy();
    expect(screen.getAllByRole('button', { name: /Novo quadro/ }).length).toBeGreaterThan(0);
    expect(screen.queryByLabelText('Coluna Para revisar')).toBeNull();
  });
});
