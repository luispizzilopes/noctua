import { describe, expect, it } from 'vitest';
import type { FolderNode } from '../services/organization/organizationService';
import {
  canMoveFolder,
  canonicalTag,
  findFolder,
  flattenFolders,
  subtreeHeight,
} from './folderTree';

function node(
  id: string,
  name: string,
  parentId: string | null,
  depth: number,
  children: FolderNode[] = [],
): FolderNode {
  return {
    id,
    name,
    parentId,
    depth,
    path: name,
    automationCount: 0,
    totalAutomationCount: 0,
    children,
  };
}

// Projetos > Kerdos > Plano  e  Outra
const plan = node('plan', 'Plano', 'kerdos', 3);
const kerdos = node('kerdos', 'Kerdos', 'projects', 2, [plan]);
const projects = node('projects', 'Projetos', null, 1, [kerdos]);
const other = node('other', 'Outra', null, 1);
const tree = [projects, other];

describe('folderTree', () => {
  it('achata a árvore com o caminho no rótulo', () => {
    expect(flattenFolders(tree).map((f) => f.label)).toEqual([
      'Projetos',
      'Projetos / Kerdos',
      'Projetos / Kerdos / Plano',
      'Outra',
    ]);
  });

  it('acha pasta em qualquer nível e mede a altura da subárvore', () => {
    expect(findFolder(tree, 'plan')?.name).toBe('Plano');
    expect(findFolder(tree, 'x')).toBeNull();
    expect(subtreeHeight(projects)).toBe(3);
    expect(subtreeHeight(other)).toBe(1);
  });

  it('recusa mover para dentro de si mesma ou de uma subpasta', () => {
    expect(canMoveFolder(tree, 'projects', 'projects')).toMatchObject({ ok: false });
    expect(canMoveFolder(tree, 'projects', 'plan')).toMatchObject({ ok: false });
  });

  it('recusa passar de 3 níveis e aceita quando cabe', () => {
    expect(canMoveFolder(tree, 'projects', 'other')).toMatchObject({
      ok: false,
      reason: expect.stringContaining('3 níveis'),
    });
    expect(canMoveFolder(tree, 'kerdos', 'other')).toEqual({ ok: true });
    expect(canMoveFolder(tree, 'plan', null)).toEqual({ ok: true });
  });

  it('recusa mover para onde já está', () => {
    expect(canMoveFolder(tree, 'kerdos', 'projects')).toMatchObject({ ok: false });
    expect(canMoveFolder(tree, 'other', null)).toMatchObject({ ok: false });
  });

  it('reaproveita a grafia da etiqueta que já existe', () => {
    const known = [{ name: 'Kerdos' }, { name: 'finanças' }];
    expect(canonicalTag(' kerdos ', known)).toBe('Kerdos');
    expect(canonicalTag('financas', known)).toBe('financas');
    expect(canonicalTag('  nova', known)).toBe('nova');
  });
});
