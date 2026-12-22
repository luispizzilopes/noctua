import { useMemo, useState } from 'react';
import { FolderPlus, Trash2 } from 'lucide-react';
import {
  Button,
  FormGrid,
  Input,
  Muted,
  Row,
  Select,
  Stack,
  Tabs,
  Toggle,
} from '../../../../../components/common';
import { WorkspaceFormModal } from '../../../../../components/forms/WorkspaceFormModal/WorkspaceFormModal';
import { useWorkspaceMutations } from '../../../../../hooks/useWorkspaces';
import { actionTypeOptions } from '../../../../../data/actionTypes';
import type { ModelProfileResponse } from '../../../../../services/modelProfile/modelProfileService';
import type {
  WorkspacePayload,
  WorkspaceResponse,
} from '../../../../../services/workspace/workspaceService';
import type {
  ActionType,
  DestinationRef,
  RepeatSettings,
  StepDocument,
  VariableDocument,
} from '../../../../../types/automation';
import {
  emptyCallback,
  emptyHttp,
  emptyPolling,
  NO_ACCOUNT,
} from '../../../../../types/automation';
import { KEY_PATTERN } from '../../../../../utils/flowGraph';
import { effectiveFields, withNewField } from '../../../../../utils/fieldMentions';
import { buildReferences } from '../../../../../utils/instructionReferences';
import { InstructionEditor } from './InstructionEditor';
import { ListEditor } from './ListEditor';
import { PermissionsEditor } from './PermissionsEditor';
import { ReturnFieldsEditor } from './ReturnFieldsEditor';
import { StepEmailForm } from './StepEmailForm';
import { StepHttpForm } from './StepHttpForm';
import { StepCallbackForm } from './StepCallbackForm';
import { StepPollingForm } from './StepPollingForm';
import { Body, PanelBox, WorkspaceAction } from './StepPanel.styles';
import { UnrestrictedBox } from './UnrestrictedBox';

interface DestinationOption {
  value: string;
  label: string;
}

interface StepPanelProps {
  step: StepDocument;
  steps: StepDocument[];
  profiles: ModelProfileResponse[];
  workspaces: WorkspaceResponse[];
  destinations: DestinationOption[];
  isStart: boolean;
  /** Variáveis da automação, para citar na instrução com {nome}. */
  variables: VariableDocument[];
  /** Erros da última gravação desta etapa por caminho ("http.url"…), para mostrar junto ao campo. */
  fieldErrors?: Record<string, string>;
  /** Depois de cadastrar um espaço de trabalho aqui mesmo: recarrega a lista da aba. */
  onWorkspacesChanged: () => void;
  onChange: (patch: Partial<StepDocument>) => void;
  onRename: (newKey: string) => void;
  onRemove: () => void;
}

const TABS = [
  { id: 'instruction', label: 'Instrução' },
  { id: 'permissions', label: 'Permissões' },
  { id: 'return', label: 'Retorno' },
  { id: 'advanced', label: 'Avançado' },
];

const numberOrNull = (value: string) => (value === '' ? null : Number(value));

export function StepPanel({
  step,
  steps,
  profiles,
  workspaces,
  destinations,
  isStart,
  variables,
  fieldErrors,
  onWorkspacesChanged,
  onChange,
  onRename,
  onRemove,
}: StepPanelProps) {
  const [selectedTab, setTab] = useState('instruction');
  const isEmail = step.actionType === 'Email';
  const isHttp = step.actionType === 'Http';
  const isPolling = step.actionType === 'HttpPolling';
  const isCallback = step.actionType === 'HttpCallback';
  // Etapa de e-mail não usa permissões nem retorno do Claude: só a aba da mensagem e as opções gerais. A HTTP também não usa
  // permissões, mas tem retorno (os campos lidos do corpo da resposta).
  const tabs = isEmail
    ? TABS.filter((item) => item.id === 'instruction' || item.id === 'advanced')
    : isHttp || isPolling || isCallback
      ? TABS.filter((item) => item.id !== 'permissions')
      : TABS;
  // Sem Claude: nenhuma das duas usa perfil de modelo, espaço de trabalho, arquivos de contexto nem o modo "sem restrições".
  const withoutClaude = isEmail || isHttp || isPolling || isCallback;
  const tab = tabs.some((item) => item.id === selectedTab) ? selectedTab : 'instruction';
  const [importingWorkspace, setImportingWorkspace] = useState(false);
  const { create: createWorkspace } = useWorkspaceMutations();
  const [keyDraft, setKeyDraft] = useState(step.key);
  const keyTaken = steps.some((other) => other !== step && other.key === keyDraft);
  const keyInvalid = !KEY_PATTERN.test(keyDraft) || keyTaken;
  const others = steps.filter((other) => other.key !== step.key);
  const references = useMemo(
    () => buildReferences(step, steps, variables),
    [step, steps, variables],
  );
  const repeat = step.repeat ?? null;

  const setRepeat = (patch: Partial<RepeatSettings>) =>
    onChange({ repeat: { ...(repeat as RepeatSettings), ...patch } });
  const destinationValue = step.destinationOverride
    ? `${step.destinationOverride.kind}:${step.destinationOverride.id}`
    : '';

  // Só a etapa de e-mail tem envio e só a HTTP tem requisição: ao entrar no tipo nasce o formulário vazio; ao sair, some
  // (o backend recusa o resto).
  function changeType(actionType: ActionType) {
    onChange({
      actionType,
      http: actionType === 'Http' ? (step.http ?? emptyHttp()) : null,
      polling: actionType === 'HttpPolling' ? (step.polling ?? emptyPolling()) : null,
      callback: actionType === 'HttpCallback' ? (step.callback ?? emptyCallback()) : null,
      email:
        actionType === 'Email'
          ? (step.email ?? {
              accountId: NO_ACCOUNT,
              recipients: [],
              templateId: null,
              subject: null,
            })
          : null,
    });
  }

  // Cadastra o espaço sem sair do fluxo e já o escolhe para esta etapa.
  async function handleImportWorkspace(payload: WorkspacePayload) {
    const created = await createWorkspace.execute(payload);
    if (!created) return;
    onWorkspacesChanged();
    onChange({ workspaceId: created.id });
    setImportingWorkspace(false);
  }

  function commitKey() {
    if (keyInvalid) return setKeyDraft(step.key);
    if (keyDraft !== step.key) onRename(keyDraft);
  }

  return (
    <PanelBox>
      <Row $wrap>
        <strong>{step.name || 'Etapa sem nome'}</strong>
        <Button size="sm" variant="danger" onClick={onRemove}>
          <Trash2 size={13} /> Remover etapa
        </Button>
      </Row>
      <Tabs items={tabs} active={tab} onChange={setTab} />

      {tab === 'instruction' && (
        <Body>
          <FormGrid $min={180}>
            <Input
              label="Nome"
              value={step.name}
              onChange={(event) => onChange({ name: event.target.value })}
            />
            <Input
              label="Chave técnica"
              value={keyDraft}
              error={
                keyInvalid
                  ? keyTaken
                    ? 'Já existe uma etapa com essa chave.'
                    : 'Letra minúscula inicial; só letras minúsculas, números e _.'
                  : null
              }
              onChange={(event) => setKeyDraft(event.target.value)}
              onBlur={commitKey}
              hint="Usada em {etapas.chave.campo}."
            />
          </FormGrid>
          <Select
            label="Tipo de ação"
            value={step.actionType}
            onChange={(event) => changeType(event.target.value as ActionType)}
            options={actionTypeOptions}
          />
          {isEmail ? (
            <StepEmailForm step={step} onChange={onChange} />
          ) : isCallback ? (
            <StepCallbackForm
              step={step}
              steps={steps}
              variables={variables}
              errors={fieldErrors}
              maxRepeatItems={step.repeat?.maxItems ?? undefined}
              onChange={onChange}
            />
          ) : isPolling ? (
            <StepPollingForm
              step={step}
              steps={steps}
              variables={variables}
              errors={fieldErrors}
              maxRepeatItems={step.repeat?.maxItems ?? undefined}
              onChange={onChange}
            />
          ) : isHttp ? (
            <StepHttpForm
              step={step}
              steps={steps}
              variables={variables}
              errors={fieldErrors}
              onChange={onChange}
            />
          ) : (
            <InstructionEditor
              value={step.instruction}
              onChange={(instruction) => onChange({ instruction })}
              fields={effectiveFields(step)}
              references={references}
              onCreateField={(name) => onChange({ returnFields: withNewField(step, name) })}
            />
          )}
          {!withoutClaude && (
            <FormGrid $min={200}>
              <Select
                label="Perfil de modelo"
                value={step.modelProfileId ?? ''}
                onChange={(event) => onChange({ modelProfileId: event.target.value || null })}
                options={[
                  { value: '', label: 'Herdar da automação' },
                  ...profiles.map((profile) => ({
                    value: profile.id,
                    label: `${profile.name} (${profile.model})`,
                  })),
                ]}
              />
              <Select
                label="Espaço de trabalho"
                value={step.workspaceId ?? ''}
                onChange={(event) => onChange({ workspaceId: event.target.value || null })}
                options={[
                  { value: '', label: 'Nenhum' },
                  ...workspaces.map((workspace) => ({
                    value: workspace.id,
                    label: workspace.name,
                  })),
                ]}
              />
            </FormGrid>
          )}
          {!withoutClaude && (
            <WorkspaceAction>
              <span aria-hidden="true" />
              <Button
                size="sm"
                onClick={() => {
                  createWorkspace.reset();
                  setImportingWorkspace(true);
                }}
              >
                <FolderPlus size={13} /> Importar pasta
              </Button>
            </WorkspaceAction>
          )}
          {isStart && <Muted>Esta é a etapa inicial (a única sem ligação de entrada).</Muted>}
        </Body>
      )}

      {tab === 'permissions' && (
        <Body>
          {step.unrestricted ? (
            <Muted>No modo "sem restrições" as permissões abaixo não se aplicam.</Muted>
          ) : (
            <PermissionsEditor
              permissions={step.permissions}
              onChange={(permissions) => onChange({ permissions })}
            />
          )}
        </Body>
      )}

      {tab === 'return' && (
        <Body>
          <ReturnFieldsEditor step={step} onChange={onChange} />
        </Body>
      )}

      {tab === 'advanced' && (
        <Body>
          <FormGrid $min={180}>
            <Input
              label="Tempo máximo (min)"
              type="number"
              min={1}
              value={step.maxDurationMinutes ?? ''}
              onChange={(event) =>
                onChange({ maxDurationMinutes: numberOrNull(event.target.value) })
              }
              hint="Em branco: padrão do tipo (RN-E05)."
            />
            <Input
              label="Tentativas extras"
              type="number"
              min={0}
              value={step.maxRetries ?? ''}
              onChange={(event) => onChange({ maxRetries: numberOrNull(event.target.value) })}
              hint="Em branco: padrão da instância (RN-E06)."
            />
          </FormGrid>
          <Row>
            <Toggle
              label="Etapa opcional"
              checked={step.optional ?? false}
              onChange={(optional) => onChange({ optional })}
            />
            Opcional: se falhar, a execução continua (RN-S10)
          </Row>
          <Select
            label="Destino desta etapa"
            value={destinationValue}
            onChange={(event) => {
              const [kind, id] = event.target.value.split(':');
              onChange({
                destinationOverride: event.target.value ? ({ kind, id } as DestinationRef) : null,
              });
            }}
            options={[{ value: '', label: 'Usar o destino da automação' }, ...destinations]}
          />
          {!withoutClaude && (
            <ListEditor
              label="Arquivos de contexto"
              hint="Caminhos relativos ao espaço de trabalho, enviados junto com a instrução (RN-S03)."
              items={step.contextFiles ?? []}
              placeholder="docs/visao-do-produto.md"
              onChange={(contextFiles) => onChange({ contextFiles })}
            />
          )}
          <Stack $gap={10}>
            <Row>
              <Toggle
                label="Repetir por item"
                checked={repeat !== null}
                onChange={(on) =>
                  onChange({
                    repeat: on
                      ? {
                          sourceStepKey: others[0]?.key ?? '',
                          field: '',
                          maxItems: null,
                          endStepKey: null,
                        }
                      : null,
                  })
                }
              />
              Repetir para cada item de uma lista de uma etapa anterior (RN-S17)
            </Row>
            {repeat && (
              <FormGrid $min={170}>
                <Select
                  label="Etapa de origem"
                  value={repeat.sourceStepKey}
                  onChange={(event) => setRepeat({ sourceStepKey: event.target.value })}
                  options={[
                    { value: '', label: 'Escolha…' },
                    ...others.map((o) => ({ value: o.key, label: o.name || o.key })),
                  ]}
                />
                <Input
                  label="Campo da lista"
                  value={repeat.field}
                  onChange={(event) => setRepeat({ field: event.target.value })}
                  hint="Um campo de lista do retorno."
                />
                <Input
                  label="Máximo de itens"
                  type="number"
                  min={1}
                  value={repeat.maxItems ?? ''}
                  onChange={(event) => setRepeat({ maxItems: numberOrNull(event.target.value) })}
                  hint="Em branco: padrão da instância (RN-S18)."
                />
                <Select
                  label="Última etapa dentro da repetição"
                  value={repeat.endStepKey ?? ''}
                  onChange={(event) => setRepeat({ endStepKey: event.target.value || null })}
                  options={[
                    { value: '', label: 'Só esta etapa' },
                    ...others.map((o) => ({ value: o.key, label: o.name || o.key })),
                  ]}
                />
              </FormGrid>
            )}
          </Stack>
          {!withoutClaude && <UnrestrictedBox step={step} onChange={onChange} />}
        </Body>
      )}
      {importingWorkspace && (
        <WorkspaceFormModal
          workspace={null}
          saving={createWorkspace.loading}
          error={createWorkspace.error}
          onSave={handleImportWorkspace}
          onClose={() => setImportingWorkspace(false)}
        />
      )}
    </PanelBox>
  );
}
