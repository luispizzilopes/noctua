import { useMemo, useState } from 'react';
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
import { useExport } from '../../hooks/usePortability';
import { useTodoLists } from '../../hooks/useTodoLists';
import type { AutomationSummaryResponse } from '../../services/automation/automationService';
import type { AutomationStatus } from '../../types/automation';
import { automationStatuses } from '../../data/automationStatus';
import {
  type AutomationAction,
  AutomationsTable,
} from './components/AutomationsTable/AutomationsTable';
import { DeleteAutomationDialog } from './components/DeleteAutomationDialog/DeleteAutomationDialog';
import { ImportModal } from './components/ImportModal/ImportModal';
import { PauseDialog } from './components/PauseDialog/PauseDialog';
import { ProblemsModal } from './components/ProblemsModal/ProblemsModal';
import { TemplatePickerModal } from './components/TemplatePickerModal/TemplatePickerModal';
import { Filters } from './AutomationsPage.styles';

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
  | null;

export function AutomationsPage() {
  const navigate = useNavigate();
  const toast = useToast();
  const [search, setSearch] = useState('');
  const [status, setStatus] = useState<AutomationStatus | ''>('');
  const { automations, loading, error, reload } = useAutomations({
    search: search.trim() || undefined,
    status: status || undefined,
  });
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
    reload();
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
      reload();
    }
  }

  async function handleDelete(automation: AutomationSummaryResponse, keepHistory: boolean) {
    const done = await actions.remove.execute(automation.id, keepHistory);
    if (done !== null) {
      toast.show('Automação excluída.', 'success');
      setDialog(null);
      reload();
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
      <Filters>
        <Input
          aria-label="Buscar"
          placeholder="Buscar por nome ou etiqueta"
          value={search}
          onChange={(event) => setSearch(event.target.value)}
        />
        <Select
          aria-label="Estado"
          value={status}
          onChange={(event) => setStatus(event.target.value as AutomationStatus | '')}
          options={STATUS_OPTIONS}
        />
      </Filters>
      <Card>
        {loading && <Loading />}
        <FormError message={error} />
        {!loading && !error && automations.length === 0 && (
          <EmptyState
            title="Nenhuma automação"
            description={
              search || status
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
          />
        )}
      </Card>

      {dialog?.type === 'templates' && (
        <TemplatePickerModal
          creating={actions.createFromTemplate.loading}
          error={actions.createFromTemplate.error}
          onPick={(template, name) => handleTemplate(template.key, name)}
          onClose={() => setDialog(null)}
        />
      )}
      {dialog?.type === 'import' && (
        <ImportModal onClose={() => setDialog(null)} onImported={reload} />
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
