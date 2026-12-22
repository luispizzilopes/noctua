import { useRef, useState, type DragEvent } from 'react';
import { ChevronDown, ChevronRight, Folder, FolderInput, Pencil, Plus, Trash2 } from 'lucide-react';
import type { FolderNode } from '../../../../services/organization/organizationService';
import { canMoveFolder, MAX_FOLDER_DEPTH } from '../../../../utils/folderTree';
import { Hint, IconButton, NodeButton, NodeRow, Panel, PanelHeader } from './FolderTree.styles';

// Seleção da árvore: todas as automações, só as sem pasta ou uma pasta.
export type FolderSelection =
  { kind: 'all' } | { kind: 'unfiled' } | { kind: 'folder'; id: string };

export const AUTOMATIONS_MIME = 'application/x-noctua-automations';
const FOLDER_MIME = 'application/x-noctua-folder';

interface FolderTreeProps {
  folders: FolderNode[];
  unfiledCount: number;
  totalCount: number;
  selection: FolderSelection;
  onSelect: (selection: FolderSelection) => void;
  onCreate: (parent: FolderNode | null) => void;
  onRename: (folder: FolderNode) => void;
  onDelete: (folder: FolderNode) => void;
  // Arrastar uma pasta para outra (nulo = raiz).
  onMoveFolder: (folderId: string, parentId: string | null) => void;
  // Soltar automações arrastadas da tabela numa pasta (nulo = sem pasta).
  onDropAutomations: (automationIds: string[], folderId: string | null) => void;
}

type Drop = { id: string | null; verdict: 'ok' | 'no' } | null;

export function FolderTree(props: FolderTreeProps) {
  const { folders, selection, onSelect } = props;
  const [collapsed, setCollapsed] = useState<Set<string>>(new Set());
  const [drop, setDrop] = useState<Drop>(null);
  const [message, setMessage] = useState<string | null>(null);
  const draggingFolder = useRef<string | null>(null);

  const toggle = (id: string) =>
    setCollapsed((current) => {
      const next = new Set(current);
      if (!next.delete(id)) next.add(id);
      return next;
    });

  // O que se arrasta (pasta ou automações) só é conhecido ao soltar; durante o arraste vale o tipo declarado.
  const dragKind = (event: DragEvent) =>
    event.dataTransfer.types.includes(FOLDER_MIME)
      ? 'folder'
      : event.dataTransfer.types.includes(AUTOMATIONS_MIME)
        ? 'automations'
        : null;

  function over(event: DragEvent, targetId: string | null) {
    const kind = dragKind(event);
    if (!kind) return;
    let verdict: 'ok' | 'no' = 'ok';
    if (kind === 'folder' && draggingFolder.current) {
      const result = canMoveFolder(folders, draggingFolder.current, targetId);
      verdict = result.ok ? 'ok' : 'no';
      setMessage(result.ok ? null : result.reason);
    }
    event.preventDefault();
    event.dataTransfer.dropEffect = verdict === 'ok' ? 'move' : 'none';
    setDrop((current) =>
      current?.id === targetId && current.verdict === verdict ? current : { id: targetId, verdict },
    );
  }

  function dropOn(event: DragEvent, targetId: string | null) {
    event.preventDefault();
    const folderId = event.dataTransfer.getData(FOLDER_MIME);
    const automations = event.dataTransfer.getData(AUTOMATIONS_MIME);
    setDrop(null);
    if (folderId) {
      const result = canMoveFolder(folders, folderId, targetId);
      if (result.ok) {
        setMessage(null);
        props.onMoveFolder(folderId, targetId);
      } else setMessage(result.reason);
    } else if (automations) {
      setMessage(null);
      props.onDropAutomations(JSON.parse(automations) as string[], targetId);
    }
  }

  const dropProps = (targetId: string | null) => ({
    onDragOver: (event: DragEvent) => over(event, targetId),
    onDragLeave: () => setDrop((current) => (current?.id === targetId ? null : current)),
    onDrop: (event: DragEvent) => dropOn(event, targetId),
  });

  const isDrop = (id: string | null) => (drop && drop.id === id ? drop.verdict : null);

  function renderNode(node: FolderNode, depth: number) {
    const active = selection.kind === 'folder' && selection.id === node.id;
    const open = !collapsed.has(node.id);
    const hasChildren = node.children.length > 0;
    return (
      <div key={node.id}>
        <NodeRow
          $active={active}
          $depth={depth}
          $drop={isDrop(node.id)}
          draggable
          onDragStart={(event) => {
            draggingFolder.current = node.id;
            event.dataTransfer.setData(FOLDER_MIME, node.id);
            event.dataTransfer.effectAllowed = 'move';
          }}
          onDragEnd={() => {
            draggingFolder.current = null;
            setDrop(null);
          }}
          {...dropProps(node.id)}
        >
          {hasChildren ? (
            <IconButton
              aria-label={open ? `Recolher ${node.name}` : `Expandir ${node.name}`}
              onClick={() => toggle(node.id)}
            >
              {open ? <ChevronDown size={14} /> : <ChevronRight size={14} />}
            </IconButton>
          ) : (
            <span style={{ width: 24 }} />
          )}
          <NodeButton
            $active={active}
            aria-current={active ? 'true' : undefined}
            onClick={() => onSelect({ kind: 'folder', id: node.id })}
          >
            <Folder size={14} aria-hidden />
            <span className="name">{node.name}</span>
            <small title="Nesta pasta e nas subpastas">{node.totalAutomationCount}</small>
          </NodeButton>
          <span className="actions">
            {node.depth < MAX_FOLDER_DEPTH && (
              <IconButton
                aria-label={`Nova subpasta em ${node.name}`}
                title="Nova subpasta"
                onClick={() => props.onCreate(node)}
              >
                <Plus size={13} />
              </IconButton>
            )}
            <IconButton
              aria-label={`Renomear ${node.name}`}
              title="Renomear"
              onClick={() => props.onRename(node)}
            >
              <Pencil size={13} />
            </IconButton>
            <IconButton
              aria-label={`Excluir ${node.name}`}
              title="Excluir"
              onClick={() => props.onDelete(node)}
            >
              <Trash2 size={13} />
            </IconButton>
          </span>
        </NodeRow>
        {hasChildren && open && node.children.map((child) => renderNode(child, depth + 1))}
      </div>
    );
  }

  return (
    <Panel aria-label="Pastas">
      <PanelHeader>
        Pastas
        <IconButton aria-label="Nova pasta" title="Nova pasta" onClick={() => props.onCreate(null)}>
          <Plus size={14} />
        </IconButton>
      </PanelHeader>
      <NodeRow $active={selection.kind === 'all'} $depth={0} $drop={null}>
        <span style={{ width: 24 }} />
        <NodeButton
          $active={selection.kind === 'all'}
          aria-current={selection.kind === 'all' ? 'true' : undefined}
          onClick={() => onSelect({ kind: 'all' })}
        >
          <Folder size={14} aria-hidden />
          <span className="name">Todas</span>
          <small>{props.totalCount}</small>
        </NodeButton>
      </NodeRow>
      {/* Sem automações na raiz não há o que mostrar; fica à vista só se for a seleção atual. */}
      {(props.unfiledCount > 0 || selection.kind === 'unfiled') && (
        <NodeRow
          $active={selection.kind === 'unfiled'}
          $depth={0}
          $drop={isDrop(null)}
          {...dropProps(null)}
        >
          <span style={{ width: 24 }} />
          <NodeButton
            $active={selection.kind === 'unfiled'}
            aria-current={selection.kind === 'unfiled' ? 'true' : undefined}
            onClick={() => onSelect({ kind: 'unfiled' })}
          >
            <FolderInput size={14} aria-hidden />
            <span className="name">Sem pasta</span>
            <small>{props.unfiledCount}</small>
          </NodeButton>
        </NodeRow>
      )}
      {folders.map((node) => renderNode(node, 0))}
      {folders.length === 0 && <Hint>Crie pastas para organizar as automações.</Hint>}
      {message && <Hint role="status">{message}</Hint>}
    </Panel>
  );
}
