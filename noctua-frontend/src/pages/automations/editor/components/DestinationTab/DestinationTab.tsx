import {
  Card,
  FormGrid,
  Muted,
  Select,
  Stack,
  Toggle,
  Row,
  Input,
} from '../../../../../components/common';
import { taskCreationModes, taskRunStates } from '../../../../../data/taskStates';
import { useBoards } from '../../../../../hooks/useBoards';
import { useTodoLists } from '../../../../../hooks/useTodoLists';
import type {
  AutomationDocument,
  DestinationKind,
  EntryColumnDocument,
  TaskCreationMode,
  TaskRunState,
} from '../../../../../types/automation';
import { withSettings } from '../../../../../utils/automationDraft';
import { AutomationEmailCard } from './AutomationEmailCard';
import { NotificationPreferencesCard } from './NotificationPreferencesCard';

interface DestinationTabProps {
  automationId: string | undefined;
  draft: AutomationDocument;
  onChange: (patch: Partial<AutomationDocument>) => void;
}

const STATES = Object.keys(taskRunStates) as TaskRunState[];

export function DestinationTab({ automationId, draft, onChange }: DestinationTabProps) {
  const { boards } = useBoards();
  const { lists } = useTodoLists();
  const destination = draft.destination;
  const settings = draft.settings ?? {};
  const board =
    destination?.kind === 'Board' ? boards.find((b) => b.id === destination.id) : undefined;
  const entryColumns = settings.entryColumns ?? [];
  const mode = settings.taskCreationMode ?? 'PerRun';

  const destinationOptions = [
    { value: '', label: 'Escolha o destino…' },
    ...boards.map((b) => ({ value: `Board:${b.id}`, label: `Quadro · ${b.name}` })),
    ...lists.map((l) => ({ value: `TodoList:${l.id}`, label: `Lista · ${l.name}` })),
  ];

  function setDestination(value: string) {
    // Trocar de destino invalida as colunas escolhidas para o quadro anterior.
    const cleared = withSettings(draft, { entryColumns: [] });
    if (!value) return onChange({ ...cleared, destination: null });
    const [kind, id] = value.split(':');
    onChange({ ...cleared, destination: { kind: kind as DestinationKind, id } });
  }

  function setEntryColumn(state: TaskRunState, columnId: string) {
    const others = entryColumns.filter((entry: EntryColumnDocument) => entry.state !== state);
    onChange(
      withSettings(draft, { entryColumns: columnId ? [...others, { state, columnId }] : others }),
    );
  }

  return (
    <Stack>
      <Card title="Destino dos resultados">
        <Stack $gap={14}>
          <Muted>
            Para onde vão as tarefas geradas pelas execuções (RN-K03). Cada etapa pode sobrescrever.
          </Muted>
          <FormGrid $min={240}>
            <Select
              label="Destino"
              value={destination ? `${destination.kind}:${destination.id}` : ''}
              onChange={(event) => setDestination(event.target.value)}
              options={destinationOptions}
            />
            <Select
              label="Modo de criação de tarefas"
              value={mode}
              onChange={(event) =>
                onChange(
                  withSettings(draft, { taskCreationMode: event.target.value as TaskCreationMode }),
                )
              }
              options={taskCreationModes.map((m) => ({ value: m.value, label: m.label }))}
            />
          </FormGrid>
          <Muted>{taskCreationModes.find((m) => m.value === mode)?.hint}</Muted>
          <Row>
            <Toggle
              label="Criar tarefa quando concluir sem ação"
              checked={settings.createTaskWhenNoAction ?? false}
              onChange={(createTaskWhenNoAction) =>
                onChange(withSettings(draft, { createTaskWhenNoAction }))
              }
            />
            Criar tarefa também quando a execução concluir sem ação (RN-K05)
          </Row>
          {mode === 'PerItem' && (
            <FormGrid>
              <Input
                label="Etapa de origem dos itens"
                value={settings.itemSource?.stepKey ?? ''}
                onChange={(event) =>
                  onChange(
                    withSettings(draft, {
                      itemSource: {
                        stepKey: event.target.value,
                        field: settings.itemSource?.field ?? '',
                      },
                    }),
                  )
                }
                hint="Chave da etapa (sem repetição por item)."
              />
              <Input
                label="Campo de lista"
                value={settings.itemSource?.field ?? ''}
                onChange={(event) =>
                  onChange(
                    withSettings(draft, {
                      itemSource: {
                        stepKey: settings.itemSource?.stepKey ?? '',
                        field: event.target.value,
                      },
                    }),
                  )
                }
              />
            </FormGrid>
          )}
        </Stack>
      </Card>

      {board && (
        <Card title="Coluna de entrada por estado">
          <Stack $gap={12}>
            <Muted>
              Em qual coluna do quadro a tarefa entra conforme o estado da execução (RN-K08).
            </Muted>
            <FormGrid $min={240}>
              {STATES.map((state) => (
                <Select
                  key={state}
                  label={taskRunStates[state].label}
                  value={
                    entryColumns.find((entry: EntryColumnDocument) => entry.state === state)
                      ?.columnId ?? ''
                  }
                  onChange={(event) => setEntryColumn(state, event.target.value)}
                  options={[
                    { value: '', label: 'Primeira coluna' },
                    ...board.columns.map((column) => ({ value: column.id, label: column.name })),
                  ]}
                />
              ))}
            </FormGrid>
          </Stack>
        </Card>
      )}

      {automationId ? (
        <AutomationEmailCard automationId={automationId} />
      ) : (
        <Card title="E-mail ao terminar">
          <Muted>Salve a automação para configurar o envio de e-mail dela.</Muted>
        </Card>
      )}

      {automationId ? (
        <NotificationPreferencesCard automationId={automationId} />
      ) : (
        <Card title="Notificações desta automação">
          <Muted>Salve a automação para configurar as notificações dela.</Muted>
        </Card>
      )}
    </Stack>
  );
}
