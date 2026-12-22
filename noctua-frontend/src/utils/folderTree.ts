import type { FolderNode } from '../services/organization/organizationService';

// Mesma regra do backend (Folder.MaxDepth): pastas têm no máximo 3 níveis.
export const MAX_FOLDER_DEPTH = 3;

export interface FlatFolder {
  node: FolderNode;
  // Nome com recuo, para listas de escolha ("Projetos / Kerdos").
  label: string;
}

export function flattenFolders(folders: FolderNode[], prefix = ''): FlatFolder[] {
  return folders.flatMap((node) => {
    const label = prefix ? `${prefix} / ${node.name}` : node.name;
    return [{ node, label }, ...flattenFolders(node.children, label)];
  });
}

export function findFolder(folders: FolderNode[], id: string): FolderNode | null {
  for (const node of folders) {
    if (node.id === id) return node;
    const found = findFolder(node.children, id);
    if (found) return found;
  }
  return null;
}

// Quantos níveis a pasta ocupa contando as subpastas (1 = sem subpastas).
export function subtreeHeight(node: FolderNode): number {
  return 1 + Math.max(0, ...node.children.map(subtreeHeight));
}

function contains(node: FolderNode, id: string): boolean {
  return node.id === id || node.children.some((child) => contains(child, id));
}

export type MoveVerdict = { ok: true } | { ok: false; reason: string };

// Antecipa as recusas do backend ao arrastar uma pasta para outra (nulo = raiz).
export function canMoveFolder(
  folders: FolderNode[],
  folderId: string,
  targetId: string | null,
): MoveVerdict {
  const folder = findFolder(folders, folderId);
  if (!folder) return { ok: false, reason: 'Pasta não encontrada.' };
  if (folder.parentId === targetId) return { ok: false, reason: 'Já está nessa pasta.' };

  const target = targetId ? findFolder(folders, targetId) : null;
  if (targetId && !target) return { ok: false, reason: 'Pasta de destino não encontrada.' };
  if (target && contains(folder, target.id))
    return { ok: false, reason: 'Uma pasta não pode ir para dentro dela mesma.' };

  const baseDepth = target ? target.depth : 0;
  if (baseDepth + subtreeHeight(folder) > MAX_FOLDER_DEPTH)
    return { ok: false, reason: `As pastas têm no máximo ${MAX_FOLDER_DEPTH} níveis.` };

  return { ok: true };
}

const normalize = (text: string) => text.trim().toLowerCase();

// Uma etiqueta digitada equivalente a uma existente reaproveita a grafia que já existe (RN-A19).
export function canonicalTag(name: string, known: { name: string }[]): string {
  const clean = name.trim();
  return known.find((tag) => normalize(tag.name) === normalize(clean))?.name ?? clean;
}
