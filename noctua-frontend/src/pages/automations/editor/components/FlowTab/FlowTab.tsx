import { useCallback, useMemo, useRef, useState } from 'react';
import { LayoutGrid, Plus, Undo2 } from 'lucide-react';
import { Button, Muted } from '../../../../../components/common';
import { useBoards } from '../../../../../hooks/useBoards';
import { useFlowPositions } from '../../../../../hooks/useFlowPositions';
import { useModelProfiles } from '../../../../../hooks/useModelProfiles';
import { useTodoLists } from '../../../../../hooks/useTodoLists';
import { useWorkspaces } from '../../../../../hooks/useWorkspaces';
import type { AutomationDocument, StepDocument } from '../../../../../types/automation';
import {
  addStep,
  autoLayout,
  connect,
  moveLink,
  removeLink,
  removeStep,
  renameStepKey,
  separateFromOthers,
  startSteps,
  unreachableSteps,
  updateLink,
  updateStep,
} from '../../../../../utils/flowGraph';
import { stepHasExternalEffect } from '../../../../../utils/stepEffects';
import { LinkPanel } from '../LinkPanel/LinkPanel';
import type { LinkFlowEdge } from '../LinkEdge/LinkEdge';
import type { StepFlowNode } from '../StepNode/StepNode';
import { StepPanel } from '../StepPanel/StepPanel';
import { FlowCanvas } from './FlowCanvas';
import { Layout, Notice, Side, Toolbar } from './FlowTab.styles';

interface FlowTabProps {
  automationKey: string;
  draft: AutomationDocument;
  onChange: (patch: Partial<AutomationDocument>) => void;
  /** Erros da última gravação por caminho do campo ("steps[1].http.url"). */
  fieldErrors?: Record<string, string>;
}

type Selection = { type: 'step'; key: string } | { type: 'link'; from: string; to: string } | null;

const HISTORY_LIMIT = 50;

// Só os erros da etapa aberta, sem o prefixo ("steps[1].http.url" → "http.url").
function stepFieldErrors(
  errors: Record<string, string> | undefined,
  index: number,
): Record<string, string> {
  const prefix = `steps[${index}].`;
  return Object.fromEntries(
    Object.entries(errors ?? {})
      .filter(([path]) => index >= 0 && path.startsWith(prefix))
      .map(([path, message]) => [path.slice(prefix.length), message]),
  );
}

export function FlowTab({ automationKey, draft, onChange, fieldErrors }: FlowTabProps) {
  const steps = draft.steps ?? [];
  const { positions, move, commit, reset, rename } = useFlowPositions(automationKey);
  const { profiles } = useModelProfiles();
  const { workspaces, reload: reloadWorkspaces } = useWorkspaces();
  const { boards } = useBoards();
  const { lists } = useTodoLists();
  const [selection, setSelection] = useState<Selection>(null);
  const [message, setMessage] = useState<string | null>(null);
  const [fitVersion, setFitVersion] = useState(0);
  const history = useRef<StepDocument[][]>([]);
  const [historySize, setHistorySize] = useState(0);

  // Alterações estruturais (adicionar, remover, ligar) entram no histórico do "desfazer"; edição de texto, não.
  const apply = useCallback(
    (next: StepDocument[], structural: boolean) => {
      if (structural) {
        history.current = [...history.current.slice(-(HISTORY_LIMIT - 1)), steps];
        setHistorySize(history.current.length);
      }
      onChange({ steps: next });
    },
    [onChange, steps],
  );

  const undo = useCallback(() => {
    const previous = history.current.pop();
    if (!previous) return;
    setHistorySize(history.current.length);
    setSelection(null);
    setMessage(null);
    onChange({ steps: previous });
  }, [onChange]);

  const starts = useMemo(() => startSteps(steps), [steps]);
  const unreachable = useMemo(() => unreachableSteps(steps), [steps]);
  const layout = useMemo(() => autoLayout(steps), [steps]);

  // Etapa sem posição salva ocupa a do layout automático, mas nunca em cima de um card já posicionado à mão.
  const placed = useMemo(() => {
    const size = { width: 230, height: 130 };
    const result: Record<string, { x: number; y: number }> = {};
    const boxes = steps
      .filter((step) => positions[step.key])
      .map((step) => ({ ...positions[step.key], ...size }));
    steps.forEach((step) => {
      if (positions[step.key]) {
        result[step.key] = positions[step.key];
        return;
      }
      const position = separateFromOthers({ ...layout[step.key], ...size }, boxes);
      boxes.push({ ...position, ...size });
      result[step.key] = position;
    });
    return result;
  }, [steps, positions, layout]);

  const nodes: StepFlowNode[] = useMemo(
    () =>
      steps.map((step) => ({
        id: step.key,
        type: 'step',
        position: placed[step.key],
        selected: selection?.type === 'step' && selection.key === step.key,
        data: {
          step,
          isStart: starts.length === 1 && starts[0] === step.key,
          unreachable: unreachable.includes(step.key),
        },
      })),
    [steps, placed, selection, starts, unreachable],
  );

  const edges: LinkFlowEdge[] = useMemo(
    () =>
      steps.flatMap((step) =>
        (step.links ?? []).map((link) => ({
          id: `${step.key}->${link.to}`,
          type: 'link' as const,
          source: step.key,
          target: link.to,
          selected:
            selection?.type === 'link' && selection.from === step.key && selection.to === link.to,
          data: { link },
        })),
      ),
    [steps, selection],
  );

  function handleAdd() {
    const { steps: next, key } = addStep(steps);
    apply(next, true);
    setSelection({ type: 'step', key });
    setMessage(null);
  }

  function handleConnect(from: string, to: string) {
    const result = connect(steps, from, to);
    if (!result.ok) return setMessage(result.reason);
    setMessage(null);
    apply(result.steps, true);
    setSelection({ type: 'link', from, to });
  }

  function handleRemoveStep(key: string) {
    apply(removeStep(steps, key), true);
    setSelection(null);
  }

  function handleRename(oldKey: string, newKey: string) {
    apply(renameStepKey(steps, oldKey, newKey), false);
    rename(oldKey, newKey);
    setSelection({ type: 'step', key: newKey });
  }

  const selectedStep =
    selection?.type === 'step' ? steps.find((step) => step.key === selection.key) : undefined;
  const selectedFrom =
    selection?.type === 'link' ? steps.find((step) => step.key === selection.from) : undefined;
  const selectedLink = selectedFrom?.links?.find(
    (link) => link.to === (selection as { to: string }).to,
  );
  const selectedTo =
    selection?.type === 'link' ? steps.find((step) => step.key === selection.to) : undefined;

  const destinations = [
    ...boards.map((board) => ({ value: `Board:${board.id}`, label: `Quadro · ${board.name}` })),
    ...lists.map((list) => ({ value: `TodoList:${list.id}`, label: `Lista · ${list.name}` })),
  ];

  return (
    <>
      <Toolbar>
        <Button variant="primary" onClick={handleAdd}>
          <Plus size={14} /> Adicionar etapa
        </Button>
        <Button disabled={historySize === 0} onClick={undo}>
          <Undo2 size={14} /> Desfazer
        </Button>
        <Button
          disabled={steps.length === 0}
          onClick={() => {
            reset();
            setFitVersion((version) => version + 1);
          }}
        >
          <LayoutGrid size={14} /> Organizar
        </Button>
        <Muted>Arraste da bolinha da direita de uma etapa até outra para ligá-las.</Muted>
      </Toolbar>

      {message && <Notice $tone="err">{message}</Notice>}
      {steps.length > 1 && starts.length > 1 && (
        <Notice $tone="warn">
          Há {starts.length} etapas sem ligação de entrada. O fluxo precisa de uma só etapa inicial
          (RN-S14).
        </Notice>
      )}
      {unreachable.length > 0 && (
        <Notice $tone="warn">
          Há etapas que não podem ser alcançadas a partir da etapa inicial.
        </Notice>
      )}

      <Layout>
        <FlowCanvas
          nodes={nodes}
          edges={edges}
          fitVersion={fitVersion}
          onSelectStep={(key) => setSelection({ type: 'step', key })}
          onSelectLink={(from, to) => setSelection({ type: 'link', from, to })}
          onClearSelection={() => setSelection(null)}
          onConnect={handleConnect}
          onMove={move}
          onMoveEnd={commit}
        />
        <Side>
          {selectedStep && (
            <StepPanel
              key={selectedStep.id ?? selectedStep.key}
              step={selectedStep}
              steps={steps}
              profiles={profiles}
              workspaces={workspaces}
              destinations={destinations}
              isStart={starts.length === 1 && starts[0] === selectedStep.key}
              variables={draft.variables ?? []}
              fieldErrors={stepFieldErrors(fieldErrors, steps.indexOf(selectedStep))}
              onWorkspacesChanged={reloadWorkspaces}
              onChange={(patch) => apply(updateStep(steps, selectedStep.key, patch), false)}
              onRename={(newKey) => handleRename(selectedStep.key, newKey)}
              onRemove={() => handleRemoveStep(selectedStep.key)}
            />
          )}
          {selection?.type === 'link' && selectedFrom && selectedTo && selectedLink && (
            <LinkPanel
              key={`${selection.from}->${selection.to}`}
              fromName={selectedFrom.name || selectedFrom.key}
              toName={selectedTo.name || selectedTo.key}
              link={selectedLink}
              position={(selectedFrom.links ?? []).findIndex((link) => link.to === selection.to)}
              total={(selectedFrom.links ?? []).length}
              approvalDeadlineHours={draft.settings?.approvalDeadlineHours ?? null}
              targetHasEffect={stepHasExternalEffect(selectedTo)}
              onChange={(patch) =>
                apply(updateLink(steps, selection.from, selection.to, patch), false)
              }
              onMove={(direction) =>
                apply(moveLink(steps, selection.from, selection.to, direction), true)
              }
              onRemove={() => {
                apply(removeLink(steps, selection.from, selection.to), true);
                setSelection(null);
              }}
            />
          )}
          {!selection && (
            <Muted>
              {steps.length === 0
                ? 'Comece adicionando a primeira etapa.'
                : 'Selecione uma etapa ou uma ligação para editar.'}
            </Muted>
          )}
        </Side>
      </Layout>
    </>
  );
}
