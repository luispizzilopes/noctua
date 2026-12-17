import { render, screen } from '@testing-library/react';
import { MemoryRouter, Route, Routes } from 'react-router-dom';
import { describe, expect, it, vi } from 'vitest';
import { ToastProvider } from '../../components/common';
import { BoardsPage } from './BoardsPage';

const state = vi.hoisted(() => ({ loading: true }));

vi.mock('../../hooks/useBoards', () => ({
  useBoards: () => ({
    boards: state.loading ? [] : [{ id: 'b1', name: 'Quadro' }],
    loading: state.loading,
    reload: vi.fn(),
    refresh: vi.fn(),
  }),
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

function tree() {
  return (
    <ToastProvider>
      <MemoryRouter initialEntries={['/boards/b1']}>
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
});
