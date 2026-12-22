import { render, screen, within } from '@testing-library/react';
import userEvent from '@testing-library/user-event';
import { MemoryRouter } from 'react-router-dom';
import { beforeEach, describe, expect, it, vi } from 'vitest';
import { ToastProvider } from '../../components/common';
import type { AutomationSummaryResponse } from '../../services/automation/automationService';
import type {
  BulkResponse,
  FolderNode,
  TagResponse,
} from '../../services/organization/organizationService';
import { AutomationsPage } from './AutomationsPage';

function summary(id: string, name: string, patch: Partial<AutomationSummaryResponse> = {}) {
  return {
    id,
    name,
    description: null,
    tags: [],
    status: 'Draft',
    currentVersion: 0,
    stepCount: 1,
    triggerCount: 1,
    destination: null,
    hasUnrestrictedStep: false,
    createdAtUtc: '2026-12-01T10:00:00Z',
    updatedAtUtc: '2026-12-01T10:00:00Z',
    folderId: null,
    ...patch,
  } satisfies AutomationSummaryResponse;
}

const kerdos: FolderNode = {
  id: 'f-kerdos',
  name: 'Kerdos',
  parentId: null,
  path: 'Kerdos',
  depth: 1,
  automationCount: 2,
  totalAutomationCount: 2,
  children: [],
};

const state = vi.hoisted(() => ({
  filters: [] as unknown[],
  bulk: vi.fn(),
  tags: [] as TagResponse[],
  items: [] as AutomationSummaryResponse[],
}));

vi.mock('../../hooks/useAutomations', () => ({
  useAutomations: (filter: unknown) => {
    state.filters.push(filter);
    return {
      automations: state.items,
      total: state.items.length,
      loading: false,
      error: null,
      reload: vi.fn(),
    };
  },
  useAutomationActions: () => {
    const mutation = () => ({
      execute: vi.fn(),
      loading: false,
      error: null,
      errors: [],
      getErrors: () => [],
      reset: vi.fn(),
    });
    return {
      activate: mutation(),
      pause: mutation(),
      resume: mutation(),
      archive: mutation(),
      unarchive: mutation(),
      duplicate: mutation(),
      remove: mutation(),
      createFromTemplate: mutation(),
    };
  },
}));
vi.mock('../../hooks/useBoards', () => ({ useBoards: () => ({ boards: [] }) }));
vi.mock('../../hooks/useTodoLists', () => ({ useTodoLists: () => ({ lists: [] }) }));
vi.mock('../../hooks/usePortability', () => ({
  useExport: () => ({ execute: vi.fn(), loading: false, error: null }),
}));
vi.mock('../../contexts/InstanceContext', () => ({
  useInstance: () => ({ status: { claudeCode: { ready: true } } }),
}));
vi.mock('../../hooks/useOrganization', () => {
  const idle = () => ({
    execute: vi.fn(),
    loading: false,
    error: null,
    errors: [],
    getErrors: () => [],
    reset: vi.fn(),
  });
  return {
    useFolders: () => ({
      folders: [kerdos],
      unfiledCount: 1,
      totalCount: 3,
      loading: false,
      error: null,
      reload: vi.fn(),
    }),
    useTags: () => ({ tags: state.tags, loading: false, error: null, reload: vi.fn() }),
    useFolderActions: () => ({ create: idle(), rename: idle(), move: idle(), remove: idle() }),
    useBulkAutomations: () => ({ ...idle(), execute: state.bulk }),
  };
});

function renderPage() {
  render(
    <MemoryRouter>
      <ToastProvider>
        <AutomationsPage />
      </ToastProvider>
    </MemoryRouter>,
  );
}

const lastFilter = () => state.filters[state.filters.length - 1] as Record<string, unknown>;

describe('AutomationsPage — pastas, etiquetas e lote', () => {
  beforeEach(() => {
    state.filters = [];
    state.bulk = vi.fn();
    state.tags = [{ id: 't1', name: 'Kerdos', color: '#3A7BD5', automationCount: 2 }];
    state.items = [
      summary('a1', 'Pesquisa', { tags: ['Kerdos'], folderId: 'f-kerdos' }),
      summary('a2', 'Plano', { folderId: 'f-kerdos' }),
      summary('a3', 'Solta'),
    ];
  });

  it('escolher uma pasta filtra a lista por ela (com subpastas) e "Sem pasta" filtra a raiz', async () => {
    renderPage();
    await userEvent.click(screen.getByRole('button', { name: /^Kerdos/ }));
    expect(lastFilter()).toMatchObject({ folderId: 'f-kerdos' });

    await userEvent.click(screen.getByRole('button', { name: /^Sem pasta/ }));
    expect(lastFilter()).toMatchObject({ unfiled: true, folderId: undefined });
  });

  it('com uma pasta escolhida e nada marcado, a barra age sobre a pasta inteira', async () => {
    state.bulk.mockResolvedValue({
      total: 2,
      done: 2,
      skipped: 0,
      failed: 0,
      items: [],
    } satisfies BulkResponse);
    renderPage();
    await userEvent.click(screen.getByRole('button', { name: /^Kerdos/ }));

    await userEvent.click(
      within(screen.getByRole('toolbar')).getByRole('button', { name: /Pausar/ }),
    );
    expect(screen.getByRole('dialog', { name: 'Pausar 2 automações?' })).toBeTruthy();
    await userEvent.click(
      within(screen.getByRole('dialog')).getByRole('button', { name: 'Pausar' }),
    );

    expect(state.bulk).toHaveBeenCalledWith(
      { kind: 'Folder', folderId: 'f-kerdos', includeSubfolders: true },
      { kind: 'Pause' },
    );
  });

  it('marcar automações abre a barra com a contagem e o lote vai por id', async () => {
    state.bulk.mockResolvedValue({
      total: 2,
      done: 2,
      skipped: 0,
      failed: 0,
      items: [],
    } satisfies BulkResponse);
    renderPage();
    expect(screen.queryByRole('toolbar')).toBeNull();

    await userEvent.click(screen.getByRole('checkbox', { name: 'Selecionar Pesquisa' }));
    await userEvent.click(screen.getByRole('checkbox', { name: 'Selecionar Plano' }));
    expect(within(screen.getByRole('toolbar')).getByText('2 selecionadas')).toBeTruthy();

    await userEvent.click(
      within(screen.getByRole('toolbar')).getByRole('button', { name: /Ativar/ }),
    );
    await userEvent.click(
      within(screen.getByRole('dialog')).getByRole('button', { name: 'Ativar' }),
    );

    expect(state.bulk).toHaveBeenCalledWith(
      { kind: 'Ids', ids: ['a1', 'a2'] },
      { kind: 'Activate' },
    );
  });

  it('mostra o resultado por automação quando a ativação é parcial', async () => {
    state.bulk.mockResolvedValue({
      total: 2,
      done: 1,
      skipped: 0,
      failed: 1,
      items: [
        { automationId: 'a1', name: 'Pesquisa', outcome: 'Done', message: null },
        {
          automationId: 'a2',
          name: 'Plano',
          outcome: 'Failed',
          message: 'O espaço de trabalho não existe.',
        },
      ],
    } satisfies BulkResponse);
    renderPage();
    await userEvent.click(screen.getByRole('checkbox', { name: 'Selecionar todas' }));
    await userEvent.click(
      within(screen.getByRole('toolbar')).getByRole('button', { name: /Ativar/ }),
    );
    await userEvent.click(
      within(screen.getByRole('dialog')).getByRole('button', { name: 'Ativar' }),
    );

    const result = await screen.findByRole('dialog', { name: 'Resultado da ação em lote' });
    expect(within(result).getByText('1 feitas')).toBeTruthy();
    expect(within(result).getByText('1 com falha')).toBeTruthy();
    expect(within(result).getByText('O espaço de trabalho não existe.')).toBeTruthy();
  });

  it('filtrar por etiqueta sem nada marcado também permite agir sobre a etiqueta', async () => {
    state.bulk.mockResolvedValue({
      total: 2,
      done: 2,
      skipped: 0,
      failed: 0,
      items: [],
    } satisfies BulkResponse);
    renderPage();
    await userEvent.click(screen.getByRole('combobox', { name: 'Etiqueta' }));
    await userEvent.click(screen.getByRole('option', { name: 'Kerdos' }));
    expect(lastFilter()).toMatchObject({ tag: 'Kerdos' });

    await userEvent.click(
      within(screen.getByRole('toolbar')).getByRole('button', { name: /Pausar/ }),
    );
    await userEvent.click(
      within(screen.getByRole('dialog')).getByRole('button', { name: 'Pausar' }),
    );

    expect(state.bulk).toHaveBeenCalledWith({ kind: 'Tag', tagId: 't1' }, { kind: 'Pause' });
  });

  it('excluir uma pasta pede confirmação com a contagem e garante que nada é excluído', async () => {
    renderPage();
    await userEvent.click(screen.getByRole('button', { name: 'Excluir Kerdos', hidden: true }));

    const dialog = screen.getByRole('dialog', { name: 'Excluir a pasta Kerdos?' });
    expect(within(dialog).getByText(/2 automações e 0 subpastas/)).toBeTruthy();
    expect(within(dialog).getByText(/Nenhuma automação é excluída/)).toBeTruthy();
  });
});
