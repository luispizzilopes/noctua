import { useEffect, useState } from 'react';
import { useBlocker, useNavigate, useParams } from 'react-router-dom';
import { ArrowLeft, FlaskConical, MessageSquarePlus, Play, Save, Zap } from 'lucide-react';
import {
  Button,
  Card,
  ConfirmDialog,
  EmptyState,
  FormError,
  Loading,
  Muted,
  StatusChip,
  Tabs,
  useToast,
} from '../../../components/common';
import { useInstance } from '../../../contexts/InstanceContext';
import { automationStatuses } from '../../../data/automationStatus';
import { useAutomationActions } from '../../../hooks/useAutomations';
import { useRunActions } from '../../../hooks/useRuns';
import { useAutomationEditor } from '../../../hooks/useAutomationEditor';
import { DestinationTab } from './components/DestinationTab/DestinationTab';
import { FlowTab } from './components/FlowTab/FlowTab';
import { GeneralTab } from './components/GeneralTab/GeneralTab';
import { PendenciesBanner } from './components/PendenciesBanner/PendenciesBanner';
import { TriggersTab } from './components/TriggersTab/TriggersTab';
import { VersionsTab } from './components/VersionsTab/VersionsTab';
import { Actions, ErrorList, Header, TabBody } from './AutomationEditorPage.styles';

const TABS = [
  { id: 'general', label: 'Geral' },
  { id: 'flow', label: 'Fluxo' },
  { id: 'triggers', label: 'Gatilhos' },
  { id: 'destination', label: 'Destino e notificações' },
  { id: 'versions', label: 'Versões' },
];

export function AutomationEditorPage() {
  const { id } = useParams();
  const navigate = useNavigate();
  const toast = useToast();
  const { status: instance } = useInstance();
  const editor = useAutomationEditor(id);
  const actions = useAutomationActions();
  const runActions = useRunActions();
  const [tab, setTab] = useState('general');
  const [problems, setProblems] = useState<string[]>([]);

  const { automation, draft, dirty } = editor;
  const isNew = !id;
  const tabs = isNew ? TABS.filter((item) => item.id !== 'versions') : TABS;

  // Alterações não salvas: confirma antes de sair (rota ou aba do navegador).
  const blocker = useBlocker(
    ({ currentLocation, nextLocation }) =>
      dirty && currentLocation.pathname !== nextLocation.pathname,
  );
  useEffect(() => {
    if (!dirty) return;
    const handler = (event: BeforeUnloadEvent) => event.preventDefault();
    window.addEventListener('beforeunload', handler);
    return () => window.removeEventListener('beforeunload', handler);
  }, [dirty]);

  async function handleSave() {
    const saved = await editor.saveDraft();
    if (!saved) return;
    toast.show('Automação salva.', 'success');
    // O blocker só libera depois que o rascunho vira o salvo; navega no próximo ciclo.
    if (isNew) window.setTimeout(() => navigate(`/automations/${saved.id}`, { replace: true }), 0);
  }

  async function handleActivate() {
    if (!automation) return;
    const activated = await actions.activate.execute(automation.id);
    if (activated) {
      editor.setAutomation(activated);
      toast.show('Automação ativada.', 'success');
    } else {
      setProblems(actions.activate.getErrors());
    }
  }

  async function handleResume() {
    if (!automation) return;
    const resumed = await actions.resume.execute(automation.id);
    if (resumed) {
      editor.setAutomation(resumed);
      toast.show('Automação retomada.', 'success');
    } else {
      setProblems(actions.resume.getErrors());
    }
  }

  async function handleRun(test: boolean) {
    if (!automation) return;
    const run = await (test ? runActions.runTest : runActions.runNow).execute(automation.id);
    if (run) {
      toast.show(test ? 'Execução de teste criada.' : 'Execução criada.', 'success');
      navigate(`/runs/${run.id}`);
    } else {
      setProblems((test ? runActions.runTest : runActions.runNow).getErrors());
    }
  }

  if (editor.loading) return <Loading />;
  if (!isNew && !automation) {
    return (
      <EmptyState
        title="Automação não encontrada"
        description={editor.loadError ?? 'Ela pode ter sido excluída.'}
        action={<Button onClick={() => navigate('/automations')}>Voltar à lista</Button>}
      />
    );
  }

  const status = automation ? automationStatuses[automation.status] : null;
  const canActivate = automation?.status === 'Draft' && !dirty;
  const canResume = automation?.status === 'Paused' || automation?.status === 'Suspended';

  return (
    <>
      <Header>
        <Button size="sm" aria-label="Voltar" onClick={() => navigate('/automations')}>
          <ArrowLeft size={14} />
        </Button>
        <h2>{draft.name || 'Nova automação'}</h2>
        {status && <StatusChip tone={status.tone} label={status.label} />}
        {automation && <Muted>v{automation.currentVersion}</Muted>}
        <Actions>
          {dirty && <Muted>Alterações não salvas</Muted>}
          {canActivate && (
            <Button variant="ok" loading={actions.activate.loading} onClick={handleActivate}>
              <Play size={14} /> Ativar
            </Button>
          )}
          {canResume && (
            <Button variant="ok" loading={actions.resume.loading} onClick={handleResume}>
              <Play size={14} /> {automation?.status === 'Suspended' ? 'Reativar' : 'Retomar'}
            </Button>
          )}
          {automation && (
            <Button
              disabled={dirty || !(instance?.claudeCode.ready ?? true)}
              title={
                dirty
                  ? 'Salve antes de editar com o Claude'
                  : instance?.claudeCode.ready === false
                    ? 'O Claude Code não está pronto: verifique a instalação e o acesso'
                    : undefined
              }
              onClick={() => navigate(`/automations/${automation.id}/assistant`)}
            >
              <MessageSquarePlus size={14} /> Editar com Claude
            </Button>
          )}
          {/* Rascunho só testa (RN-A06); depois de ativada, a automação executa de verdade. */}
          {automation && automation.status === 'Draft' && (
            <Button
              disabled={dirty}
              loading={runActions.runTest.loading}
              onClick={() => handleRun(true)}
              title={dirty ? 'Salve antes de executar' : undefined}
            >
              <FlaskConical size={14} /> Testar
            </Button>
          )}
          {automation && automation.status !== 'Draft' && automation.status !== 'Archived' && (
            <Button
              disabled={dirty}
              loading={runActions.runNow.loading}
              onClick={() => handleRun(false)}
              title={dirty ? 'Salve antes de executar' : undefined}
            >
              <Zap size={14} /> Executar agora
            </Button>
          )}
          <Button
            variant="primary"
            loading={editor.saving}
            disabled={!dirty && !isNew}
            onClick={handleSave}
          >
            <Save size={14} /> Salvar
          </Button>
        </Actions>
      </Header>

      {editor.saveErrors.length > 0 && (
        <FormError
          message={
            editor.saveErrors.length === 1
              ? editor.saveErrors[0]
              : 'Corrija os problemas abaixo para salvar.'
          }
        />
      )}
      {editor.saveErrors.length > 1 && (
        <Card>
          <ErrorList>
            {editor.saveErrors.map((message, index) => (
              <li key={index}>{message}</li>
            ))}
          </ErrorList>
        </Card>
      )}

      {automation && automation.pendencies.length > 0 && (
        <PendenciesBanner automation={automation} onResolved={editor.setAutomation} />
      )}
      {automation && automation.status !== 'Active' && automation.activationProblems.length > 0 && (
        <Card title="O que falta para ativar">
          <ErrorList>
            {automation.activationProblems.map((problem, index) => (
              <li key={index}>{problem.message}</li>
            ))}
          </ErrorList>
        </Card>
      )}

      <Tabs items={tabs} active={tab} onChange={setTab} />
      <TabBody>
        {tab === 'general' && <GeneralTab draft={draft} onChange={editor.update} />}
        {tab === 'flow' && (
          <FlowTab
            automationKey={id ?? 'new'}
            draft={draft}
            onChange={editor.update}
            fieldErrors={editor.saveFieldErrors}
          />
        )}
        {tab === 'triggers' && (
          <TriggersTab
            automationId={id}
            version={automation?.currentVersion}
            dirty={dirty}
            draft={draft}
            onChange={editor.update}
          />
        )}
        {tab === 'destination' && (
          <DestinationTab automationId={id} draft={draft} onChange={editor.update} />
        )}
        {tab === 'versions' && automation && (
          <VersionsTab automation={automation} dirty={dirty} onRestored={editor.setAutomation} />
        )}
      </TabBody>

      {blocker.state === 'blocked' && (
        <ConfirmDialog
          title="Alterações não salvas"
          confirmLabel="Sair sem salvar"
          danger
          onConfirm={() => blocker.proceed()}
          onCancel={() => blocker.reset()}
        >
          Há alterações que ainda não foram salvas. Sair agora as descarta.
        </ConfirmDialog>
      )}

      {problems.length > 0 && (
        <ConfirmDialog
          title="Não foi possível concluir"
          confirmLabel="Entendi"
          onConfirm={() => setProblems([])}
          onCancel={() => setProblems([])}
        >
          <ErrorList>
            {problems.map((problem, index) => (
              <li key={index}>{problem}</li>
            ))}
          </ErrorList>
        </ConfirmDialog>
      )}
    </>
  );
}
