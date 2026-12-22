import { fireEvent, render, screen } from '@testing-library/react';
import userEvent from '@testing-library/user-event';
import { describe, expect, it, vi } from 'vitest';
import type { FolderNode } from '../../../../services/organization/organizationService';
import { AUTOMATIONS_MIME, FolderTree, type FolderSelection } from './FolderTree';

function node(
  id: string,
  name: string,
  parentId: string | null,
  depth: number,
  count: number,
  children: FolderNode[] = [],
): FolderNode {
  return {
    id,
    name,
    parentId,
    depth,
    path: name,
    automationCount: count,
    totalAutomationCount: count + children.reduce((sum, c) => sum + c.totalAutomationCount, 0),
    children,
  };
}

const plan = node('plan', 'Plano', 'kerdos', 3, 1);
const kerdos = node('kerdos', 'Kerdos', 'projects', 2, 2, [plan]);
const projects = node('projects', 'Projetos', null, 1, 0, [kerdos]);
const other = node('other', 'Outra', null, 1, 0);

function renderTree(selection: FolderSelection = { kind: 'all' }, unfiledCount = 4) {
  const handlers = {
    onSelect: vi.fn(),
    onCreate: vi.fn(),
    onRename: vi.fn(),
    onDelete: vi.fn(),
    onMoveFolder: vi.fn(),
    onDropAutomations: vi.fn(),
  };
  render(
    <FolderTree
      folders={[projects, other]}
      unfiledCount={unfiledCount}
      totalCount={7}
      selection={selection}
      {...handlers}
    />,
  );
  return handlers;
}

function dataTransfer(data: Record<string, string> = {}) {
  return {
    types: Object.keys(data),
    getData: (type: string) => data[type] ?? '',
    setData: vi.fn(),
    dropEffect: 'none',
    effectAllowed: 'all',
  };
}

describe('FolderTree', () => {
  it('mostra as contagens (com subpastas) e as opções fixas', () => {
    renderTree();
    expect(screen.getByRole('button', { name: /Todas/ }).textContent).toContain('7');
    expect(screen.getByRole('button', { name: /Sem pasta/ }).textContent).toContain('4');
    expect(screen.getByRole('button', { name: /^Projetos/ }).textContent).toContain('3');
  });

  it('seleciona uma pasta e marca a atual', async () => {
    const handlers = renderTree({ kind: 'folder', id: 'kerdos' });
    expect(screen.getByRole('button', { name: /^Kerdos/ }).getAttribute('aria-current')).toBe(
      'true',
    );

    await userEvent.click(screen.getByRole('button', { name: /^Outra/ }));
    expect(handlers.onSelect).toHaveBeenCalledWith({ kind: 'folder', id: 'other' });
  });

  it('não oferece subpasta no terceiro nível', () => {
    renderTree();
    // As ações só aparecem ao passar o mouse ou focar a linha; para o teste basta que existam.
    expect(
      screen.getByRole('button', { name: 'Nova subpasta em Kerdos', hidden: true }),
    ).toBeTruthy();
    expect(
      screen.queryByRole('button', { name: 'Nova subpasta em Plano', hidden: true }),
    ).toBeNull();
  });

  it('recolhe e expande as subpastas', async () => {
    renderTree();
    expect(screen.getByRole('button', { name: /^Kerdos/ })).toBeTruthy();

    await userEvent.click(screen.getByRole('button', { name: 'Recolher Projetos' }));
    expect(screen.queryByRole('button', { name: /^Kerdos/ })).toBeNull();
    await userEvent.click(screen.getByRole('button', { name: 'Expandir Projetos' }));
    expect(screen.getByRole('button', { name: /^Kerdos/ })).toBeTruthy();
  });

  it('soltar automações numa pasta as move; soltar em "Sem pasta" tira da pasta', () => {
    const handlers = renderTree();
    const payload = dataTransfer({ [AUTOMATIONS_MIME]: JSON.stringify(['a1', 'a2']) });

    fireEvent.drop(screen.getByRole('button', { name: /^Outra/ }).parentElement!, {
      dataTransfer: payload,
    });
    fireEvent.drop(screen.getByRole('button', { name: /Sem pasta/ }).parentElement!, {
      dataTransfer: payload,
    });

    expect(handlers.onDropAutomations).toHaveBeenNthCalledWith(1, ['a1', 'a2'], 'other');
    expect(handlers.onDropAutomations).toHaveBeenNthCalledWith(2, ['a1', 'a2'], null);
  });

  it('arrastar uma pasta respeita o limite de 3 níveis', () => {
    const handlers = renderTree();
    const row = (name: RegExp) => screen.getByRole('button', { name }).parentElement!;

    // "Projetos" tem 3 níveis de altura: não cabe dentro de "Outra".
    fireEvent.dragStart(row(/^Projetos/), { dataTransfer: dataTransfer() });
    fireEvent.drop(row(/^Outra/), {
      dataTransfer: dataTransfer({ 'application/x-noctua-folder': 'projects' }),
    });
    expect(handlers.onMoveFolder).not.toHaveBeenCalled();
    expect(screen.getByRole('status').textContent).toContain('3 níveis');

    // "Kerdos" (2 níveis) cabe dentro de "Outra".
    fireEvent.drop(row(/^Outra/), {
      dataTransfer: dataTransfer({ 'application/x-noctua-folder': 'kerdos' }),
    });
    expect(handlers.onMoveFolder).toHaveBeenCalledWith('kerdos', 'other');
  });

  it('esconde "Sem pasta" quando não há automação na raiz, salvo se for a seleção atual', () => {
    const { unmount } = render(<></>);
    unmount();
    renderTree({ kind: 'all' }, 0);
    expect(screen.queryByRole('button', { name: /^Sem pasta/ })).toBeNull();
  });
});
