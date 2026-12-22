import { useEffect, useMemo, useState } from 'react';
import { Link, useNavigate } from 'react-router-dom';
import { Download, FileUp, LayoutTemplate, MessageSquarePlus, Plus } from 'lucide-react';
import {
  Button,
  Card,
  EmptyState,
  FormError,
  Input,
  Loading,
  PageHeader,
  Select,
  useToast,
} from '../../components/common';
import { useInstance } from '../../contexts/InstanceContext';
import { useAutomationActions, useAutomations } from '../../hooks/useAutomations';
import { useBoards } from '../../hooks/useBoards';
import {
  useBulkAutomations,
  useFolderActions,
  useFolders,
  useTags,
} from '../../hooks/useOrganization';
import { useExport } from '../../hooks/usePortability';
import { useTodoLists } from '../../hooks/useTodoLists';
import type { AutomationSummaryResponse } from '../../services/automation/automationService';
import type { AutomationStatus } from '../../types/automation';
import type {
  BulkAction,
  BulkResponse,
  BulkSelector,
  FolderNode,
} from '../../services/organization/organizationService';
import { findFolder, flattenFolders } from '../../utils/folderTree';
import { automationStatuses } from '../../data/automationStatus';
import {
  type AutomationAction,
  AutomationsTable,
} from './components/AutomationsTable/AutomationsTable';
import { BulkBar } from './components/BulkBar/BulkBar';
import { BulkConfirmDialog } from './components/BulkBar/BulkConfirmDialog';
import { BulkResultModal } from './components/BulkResultModal/BulkResultModal';
import { DeleteAutomationDialog } from './components/DeleteAutomationDialog/DeleteAutomationDialog';
import { DeleteFolderDialog } from './components/DeleteFolderDialog/DeleteFolderDialog';
import { FolderFormModal } from './components/FolderFormModal/FolderFormModal';
import { FolderTree, type FolderSelection } from './components/FolderTree/FolderTree';
import { ImportModal } from './components/ImportModal/ImportModal';
import { PauseDialog } from './components/PauseDialog/PauseDialog';
import { ProblemsModal } from './components/ProblemsModal/ProblemsModal';
import { TemplatePickerModal } from './components/TemplatePickerModal/TemplatePickerModal';
import { Filters, Main, Split } from './AutomationsPage.styles';

const ALL_TAGS = '';

const STATUS_OPTIONS = [
  { value: '', label: 'Todos os estados' },
  ...(Object.keys(automationStatuses) as AutomationStatus[]).map((value) => ({
    value,
    label: automationStatuses[value].label,
  })),
];

type Dialog =
  | { type: 'templates' }
  | { type: 'import' }
  | { type: 'pause'; automation: AutomationSummaryResponse }
  | { type: 'delete'; automation: AutomationSummaryResponse }
  | { type: 'problems'; title: string; intro: string; problems: string[] }
  | { type: 'folder-form'; mode: FolderFormMode }
  | { type: 'folder-delete'; folder: FolderNode }
  | { type: 'bulk-confirm'; action: BulkAction; scope: BulkScope }
  | { type: 'bulk-result'; result: BulkResponse }
  | null;

type FolderFormMode =
  { type: 'create'; parent: FolderNode | null } | { type: 'rename'; folder: FolderNode };

// A quem a ação em lote se aplica: a seleção marcada, uma pasta (com subpastas) ou uma etiqueta (RN-A21).
interface BulkScope {
  selector: BulkSelector;
  count: number;
  description: string;
}

export function AutomationsPage() {
  const navigate = useNavigate();
  const toast = useToast();
  const [search, setSearch] = useState('');
  const [status, setStatus] = useState<AutomationStatus | ''>('');
  const [selection, setSelection] = useState<FolderSelection>({ kind: 'all' });
  const [tagFilter, setTagFilter] = useState(ALL_TAGS);
  const [selected, setSelected] = useState<ReadonlySet<string>>(new Set());
  const { automations, loading, error, reload } = useAutomations({
    search: search.trim() || undefined,
    status: status || undefined,
    tag: tagFilter || undefined,
    folderId: selection.kind === 'folder' ? selection.id : undefined,
    unfiled: selection.kind === 'unfiled' || undefined,
  });
  const tree = useFolders();
  const tagList = useTags();
  const folderActions = useFolderActions();
  const bulk = useBulkAutomations();
  const { boards } = useBoards();
  const { lists } = useTodoLists();
  const actions = useAutomationActions();
  const exporter = useExport();
  const { status: instance } = useInstance();
  const claudeReady = instance?.claudeCode.ready ?? true;
  const [dialog, setDialog] = useState<Dialog>(null);
  const [busyId, setBusyId] = useState<string | null>(null);

  const destinationNames = useMemo(() => {
    const map = new Map<string, string>();
    boards.forEach((board) => map.set(board.id, `Quadro ${board.name}`));
    lists.forEach((list) => map.set(list.id, `Lista ${list.name}`));
    return map;
  }, [boards, lists]);

  const flatFolders = useMemo(() => flattenFolders(tree.folders), [tree.folders]);
  const folderPaths = useMemo(
    () => new Map(flatFolders.map(({ node }) => [node.id, node.path])),
    [flatFolders],
  );
  const tagColors = useMemo(
    () => new Map(tagList.tags.map((tag) => [tag.name.toLowerCase(), tag.color])),
    [tagList.tags],
  );
  const selectedFolder =
    selection.kind === 'folder' ? findFolder(tree.folders, selection.id) : null;
  const selectedTag = tagList.tags.find(
    (tag) => tag.name.toLowerCase() === tagFilter.toLowerCase(),
  );

  // Quem sumiu da lista (filtro, exclusão, ação em lote) sai da seleção.
  useEffect(() => {
    setSelected((current) => {
      const present = new Set(automations.map((a) => a.id));
      const kept = [...current].filter((id) => present.has(id));
      return kept.length === current.size ? current : new Set(kept);
    });
  }, [automations]);

  function reloadAll() {
    reload();
    tree.reload();
    tagList.reload();
  }

  const destinationName = (automation: AutomationSummaryResponse) =>
    automation.destination
      ? (destinationNames.get(automation.destination.id) ?? 'Destino removido')
      : null;

  async function run<T>(
    id: string,
    work: () => Promise<T | null>,
    success: string,
    failureTitle: string,
    failure: () => string[],
  ) {
    setBusyId(id);
    const result = await work();
    setBusyId(null);
    if (result === null) {
      setDialog({
        type: 'problems',
        title: failureTitle,
        intro: 'A ação não foi concluída:',
        problems: failure(),
      });
      return;
    }
    toast.show(success, 'success');
    reloadAll();
  }

  async function handleAction(action: AutomationAction, automation: AutomationSummaryResponse) {
    switch (action) {
      case 'activate':
        return run(
          automation.id,
          () => actions.activate.execute(automation.id),
          'Automação ativada.',
          'Não foi possível ativar',
          () => actions.activate.getErrors(),
        );
      case 'resume':
        return run(
          automation.id,
          () => actions.resume.execute(automation.id),
          'Automação retomada.',
          'Não foi possível retomar',
          () => actions.resume.getErrors(),
        );
      case 'unarchive':
        return run(
          automation.id,
          () => actions.unarchive.execute(automation.id),
          'Automação desarquivada.',
          'Não foi possível desarquivar',
          () => actions.unarchive.getErrors(),
        );
      case 'archive':
        return run(
          automation.id,
          () => actions.archive.execute(automation.id),
          'Automação arquivada.',
          'Não foi possível arquivar',
          () => actions.archive.getErrors(),
        );
      case 'duplicate':
        return run(
          automation.id,
          () => actions.duplicate.execute(automation.id),
          'Automação duplicada.',
          'Não foi possível duplicar',
          () => actions.duplicate.getErrors(),
        );
      case 'pause':
        actions.pause.reset();
        return setDialog({ type: 'pause', automation });
      case 'delete':
        actions.remove.reset();
        return setDialog({ type: 'delete', automation });
      case 'export': {
        setBusyId(automation.id);
        const fileName = await exporter.execute({
          automationIds: [automation.id],
          includeDependencies: true,
        });
        setBusyId(null);
        return fileName
          ? toast.show(`Exportado em ${fileName}.`, 'success')
          : toast.show(exporter.error ?? 'Não foi possível exportar.', 'error');
      }
    }
  }

  async function handlePause(automation: AutomationSummaryResponse, cancelRunning: boolean) {
    const result = await actions.pause.execute(automation.id, cancelRunning);
    if (result) {
      toast.show('Automação pausada.', 'success');
      setDialog(null);
      reloadAll();
    }
  }

  async function handleDelete(automation: AutomationSummaryResponse, keepHistory: boolean) {
    const done = await actions.remove.execute(automation.id, keepHistory);
    if (done !== null) {
      toast.show('Automação excluída.', 'success');
      setDialog(null);
      reloadAll();
    }
  }

  async function handleExportAll() {
    const ids = automations.filter((a) => a.status !== 'Archived').map((a) => a.id);
    if (ids.length === 0) return;
    const fileName = await exporter.execute({ automationIds: ids, includeDependencies: true });
    if (fileName) toast.show(`Exportado em ${fileName}.`, 'success');
    else toast.show(exporter.error ?? 'Não foi possível exportar.', 'error');
  }

  async function handleTemplate(templateKey: string, name: string | undefined) {
    const created = await actions.createFromTemplate.execute(templateKey, name);
    if (created) {
      setDialog(null);
      navigate(`/automations/${created.id}`);
    }
  }

  // ---------- pastas

  function openFolderForm(mode: FolderFormMode) {
    folderActions.create.reset();
    folderActions.rename.reset();
    setDialog({ type: 'folder-form', mode });
  }

  async function handleFolderSubmit(mode: FolderFormMode, name: string) {
    const saved =
      mode.type === 'create'
        ? await folderActions.create.execute(name, mode.parent?.id ?? null)
        : await folderActions.rename.execute(mode.folder.id, name);
    if (saved) {
      toast.show(mode.type === 'create' ? 'Pasta criada.' : 'Pasta renomeada.', 'success');
      setDialog(null);
      reloadAll();
    }
  }

  async function handleFolderDelete(folder: FolderNode) {
    const done = await folderActions.remove.execute(folder.id);
    if (done) {
      toast.show('Pasta excluída. Nenhuma automação foi excluída.', 'success');
      setDialog(null);
      // Quem estava olhando a pasta excluída (ou uma subpasta dela) volta para "Todas".
      setSelection((current) =>
        current.kind === 'folder' && findFolder([folder], current.id) ? { kind: 'all' } : current,
      );
      reloadAll();
    }
  }

  async function handleMoveFolder(folderId: string, parentId: string | null) {
    const moved = await folderActions.move.execute(folderId, parentId);
    if (moved) {
      toast.show('Pasta movida.', 'success');
      reloadAll();
    } else toast.show(folderActions.move.error ?? 'Não foi possível mover a pasta.', 'error');
  }

  // ---------- lote (RN-A21)

  const selectionScope = (): BulkScope => ({
    selector: { kind: 'Ids', ids: [...selected] },
    count: selected.size,
    description: `${selected.size} ${selected.size === 1 ? 'automação selecionada' : 'automações selecionadas'}.`,
  });

  // Com nada marcado, uma pasta (ou etiqueta) escolhida vira o alvo das ações: "pausar tudo do Kerdos".
  function scopeFromFilters(): BulkScope | null {
    if (selectedFolder && !tagFilter)
      return {
        selector: { kind: 'Folder', folderId: selectedFolder.id, includeSubfolders: true },
        count: selectedFolder.totalAutomationCount,
        description: `Todas as automações da pasta ${selectedFolder.path}, incluindo as subpastas.`,
      };
    if (selectedTag && selection.kind === 'all')
      return {
        selector: { kind: 'Tag', tagId: selectedTag.id },
        count: selectedTag.automationCount,
        description: `Todas as automações com a etiqueta ${selectedTag.name}.`,
      };
    return null;
  }

  const scope = selected.size > 0 ? selectionScope() : scopeFromFilters();

  function requestBulk(action: BulkAction) {
    if (!scope) return;
    bulk.reset();
    setDialog({ type: 'bulk-confirm', action, scope });
  }

  async function confirmBulk(action: BulkAction, target: BulkScope) {
    const result = await bulk.execute(target.selector, action);
    if (result) {
      setSelected(new Set());
      setDialog({ type: 'bulk-result', result });
      reloadAll();
    }
  }

  // Arrastar automações da tabela para uma pasta: ação direta; só mostra o resultado se algo falhar.
  async function handleDropAutomations(ids: string[], folderId: string | null) {
    const result = await bulk.execute({ kind: 'Ids', ids }, { kind: 'Move', folderId });
    if (!result) return toast.show(bulk.error ?? 'Não foi possível mover.', 'error');
    if (result.failed > 0) setDialog({ type: 'bulk-result', result });
    else
      toast.show(
        result.done > 0
          ? `${result.done} ${result.done === 1 ? 'automação movida' : 'automações movidas'}.`
          : 'As automações já estavam nessa pasta.',
        'success',
      );
    setSelected(new Set());
    reloadAll();
  }

  const toggleOne = (id: string) =>
    setSelected((current) => {
      const next = new Set(current);
      if (!next.delete(id)) next.add(id);
      return next;
    });

  const toggleAll = (checked: boolean) =>
    setSelected(checked ? new Set(automations.map((a) => a.id)) : new Set());

  const filtered = Boolean(search || status || tagFilter || selection.kind !== 'all');

  return (
    <>
      <PageHeader
        title="Automações"
        subtitle="Fluxos que o Claude executa sozinho, no horário que você definir"
        actions={
          <>
            <Button onClick={() => setDialog({ type: 'import' })}>
              <FileUp size={14} /> Importar
            </Button>
            <Button
              onClick={handleExportAll}
              disabled={automations.length === 0}
              loading={exporter.loading}
            >
              <Download size={14} /> Exportar todas
            </Button>
            <Button
              variant="primary"
              disabled={!claudeReady}
              title={
                claudeReady
                  ? undefined
                  : 'O Claude Code não está pronto: verifique a instalação e o acesso'
              }
              onClick={() => navigate('/automations/assistant')}
            >
              <MessageSquarePlus size={14} /> Criar com Claude
            </Button>
            {!claudeReady && <Link to="/settings">Configurações</Link>}
            <Button
              onClick={() => {
                actions.createFromTemplate.reset();
                setDialog({ type: 'templates' });
              }}
            >
              <LayoutTemplate size={14} /> Usar modelo
            </Button>
            <Button onClick={() => navigate('/automations/new')}>
              <Plus size={14} /> Nova automação
            </Button>
          </>
        }
      />
      <Split>
        <FolderTree
          folders={tree.folders}
          unfiledCount={tree.unfiledCount}
          totalCount={tree.totalCount}
          selection={selection}
          onSelect={(next) => {
            setSelection(next);
            setSelected(new Set());
          }}
          onCreate={(parent) => openFolderForm({ type: 'create', parent })}
          onRename={(folder) => openFolderForm({ type: 'rename', folder })}
          onDelete={(folder) => {
            folderActions.remove.reset();
            setDialog({ type: 'folder-delete', folder });
          }}
          onMoveFolder={handleMoveFolder}
          onDropAutomations={handleDropAutomations}
        />
        <Main>
          <Filters>
            <Input
              aria-label="Buscar"
              placeholder="Buscar por nome"
              value={search}
              onChange={(event) => setSearch(event.target.value)}
            />
            <Select
              aria-label="Estado"
              value={status}
              onChange={(event) => setStatus(event.target.value as AutomationStatus | '')}
              options={STATUS_OPTIONS}
            />
            <Select
              aria-label="Etiqueta"
              value={tagFilter}
              onChange={(event) => {
                setTagFilter(event.target.value);
                setSelected(new Set());
              }}
              options={[
                { value: ALL_TAGS, label: 'Todas as etiquetas' },
                ...tagList.tags.map((tag) => ({ value: tag.name, label: tag.name })),
              ]}
            />
          </Filters>
          {scope && (
            <BulkBar
              title={
                selected.size > 0
                  ? `${selected.size} ${selected.size === 1 ? 'selecionada' : 'selecionadas'}`
                  : selectedFolder
                    ? `Pasta ${selectedFolder.name}`
                    : `Etiqueta ${selectedTag?.name}`
              }
              subtitle={
                selected.size > 0
                  ? undefined
                  : selectedFolder
                    ? `${scope.count} automações, com as subpastas`
                    : `${scope.count} automações`
              }
              folders={flatFolders.map(({ node, label }) => ({ id: node.id, label }))}
              tagNames={tagList.tags.map((tag) => tag.name)}
              busy={bulk.loading}
              onClear={selected.size > 0 ? () => setSelected(new Set()) : undefined}
              onRequest={requestBulk}
            />
          )}
          <Card>
            {loading && <Loading />}
            <FormError message={error} />
            {!loading && !error && automations.length === 0 && (
              <EmptyState
                title="Nenhuma automação"
                description={
                  filtered
                    ? 'Nenhuma automação com esses filtros.'
                    : 'Crie uma do zero, a partir de um modelo ou importe um arquivo.'
                }
                action={
                  <Button variant="primary" onClick={() => navigate('/automations/new')}>
                    Nova automação
                  </Button>
                }
              />
            )}
            {automations.length > 0 && (
              <AutomationsTable
                automations={automations}
                destinationName={destinationName}
                busyId={busyId}
                onOpen={(automation) => navigate(`/automations/${automation.id}`)}
                onAction={handleAction}
                selectedIds={selected}
                onToggle={toggleOne}
                onToggleAll={toggleAll}
                tagColor={(name) => tagColors.get(name.toLowerCase()) ?? null}
                folderPath={
                  selection.kind === 'folder'
                    ? undefined
                    : (automation) =>
                        automation.folderId ? (folderPaths.get(automation.folderId) ?? null) : null
                }
              />
            )}
          </Card>
        </Main>
      </Split>

      {dialog?.type === 'templates' && (
        <TemplatePickerModal
          creating={actions.createFromTemplate.loading}
          error={actions.createFromTemplate.error}
          onPick={(template, name) => handleTemplate(template.key, name)}
          onClose={() => setDialog(null)}
        />
      )}
      {dialog?.type === 'import' && (
        <ImportModal onClose={() => setDialog(null)} onImported={reloadAll} />
      )}
      {dialog?.type === 'pause' && (
        <PauseDialog
          name={dialog.automation.name}
          loading={actions.pause.loading}
          error={actions.pause.error}
          onConfirm={(cancelRunning) => handlePause(dialog.automation, cancelRunning)}
          onCancel={() => setDialog(null)}
        />
      )}
      {dialog?.type === 'delete' && (
        <DeleteAutomationDialog
          name={dialog.automation.name}
          loading={actions.remove.loading}
          error={actions.remove.error}
          onConfirm={(keepHistory) => handleDelete(dialog.automation, keepHistory)}
          onCancel={() => setDialog(null)}
        />
      )}
      {dialog?.type === 'folder-form' && (
        <FolderFormModal
          mode={dialog.mode}
          loading={folderActions.create.loading || folderActions.rename.loading}
          error={folderActions.create.error ?? folderActions.rename.error}
          onSubmit={(name) => handleFolderSubmit(dialog.mode, name)}
          onClose={() => setDialog(null)}
        />
      )}
      {dialog?.type === 'folder-delete' && (
        <DeleteFolderDialog
          folder={dialog.folder}
          parentName={
            dialog.folder.parentId
              ? (findFolder(tree.folders, dialog.folder.parentId)?.path ?? null)
              : null
          }
          loading={folderActions.remove.loading}
          error={folderActions.remove.error}
          onConfirm={() => handleFolderDelete(dialog.folder)}
          onCancel={() => setDialog(null)}
        />
      )}
      {dialog?.type === 'bulk-confirm' && (
        <BulkConfirmDialog
          action={dialog.action}
          count={dialog.scope.count}
          scope={dialog.scope.description}
          destinationName={
            dialog.action.kind === 'Move' && dialog.action.folderId
              ? (folderPaths.get(dialog.action.folderId) ?? null)
              : null
          }
          loading={bulk.loading}
          error={bulk.error}
          onConfirm={() => confirmBulk(dialog.action, dialog.scope)}
          onCancel={() => setDialog(null)}
        />
      )}
      {dialog?.type === 'bulk-result' && (
        <BulkResultModal result={dialog.result} onClose={() => setDialog(null)} />
      )}
      {dialog?.type === 'problems' && (
        <ProblemsModal
          title={dialog.title}
          intro={dialog.intro}
          problems={dialog.problems}
          onClose={() => setDialog(null)}
        />
      )}
    </>
  );
}
