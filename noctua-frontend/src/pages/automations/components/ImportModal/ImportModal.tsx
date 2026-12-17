import { useState } from 'react';
import { Link } from 'react-router-dom';
import { Button, Chip, FormError, Modal, Muted, Row, Stack } from '../../../../components/common';
import { actionTypes } from '../../../../data/actionTypes';
import { useAnalyzeImport, useConfirmImport } from '../../../../hooks/usePortability';
import type {
  ImportAnalysisResponse,
  ImportDecision,
  ImportItemKind,
  ImportResultResponse,
} from '../../../../services/portability/portabilityService';
import { type Choice, ConflictChoice } from './ConflictChoice';
import { Block, Danger, FileInput, Instruction, Warning } from './ImportModal.styles';

interface ImportModalProps {
  onClose: () => void;
  onImported: () => void;
}

const key = (kind: ImportItemKind, name: string) => `${kind}:${name}`;

export function ImportModal({ onClose, onImported }: ImportModalProps) {
  const analyze = useAnalyzeImport();
  const confirm = useConfirmImport();
  const [file, setFile] = useState<File | null>(null);
  const [analysis, setAnalysis] = useState<ImportAnalysisResponse | null>(null);
  const [choices, setChoices] = useState<Record<string, Choice>>({});
  const [result, setResult] = useState<ImportResultResponse | null>(null);

  async function handleAnalyze() {
    if (!file) return;
    const response = await analyze.execute(file);
    if (!response) return;
    const initial: Record<string, Choice> = {};
    const add = (
      kind: ImportItemKind,
      name: string,
      conflict: { actions: Choice['action'][] } | null,
    ) => {
      if (!conflict) return;
      const action = conflict.actions.includes('Copy') ? 'Copy' : conflict.actions[0];
      initial[key(kind, name)] = { action, newName: `${name} (importada)` };
    };
    response.automations.forEach((item) => add('Automation', item.name, item.conflict));
    response.modelProfiles.forEach((item) => add('ModelProfile', item.name, item.conflict));
    response.boards.forEach((item) => add('Board', item.name, item.conflict));
    setChoices(initial);
    setAnalysis(response);
  }

  async function handleConfirm() {
    if (!file || !analysis) return;
    const decisions: ImportDecision[] = Object.entries(choices).map(([id, choice]) => {
      const [kind, ...rest] = id.split(':');
      return {
        kind: kind as ImportItemKind,
        name: rest.join(':'),
        action: choice.action,
        newName: choice.action === 'Copy' ? choice.newName.trim() : null,
      };
    });
    const response = await confirm.execute(file, analysis.analysisHash, decisions);
    if (response) {
      setResult(response);
      onImported();
    }
  }

  const setChoice = (kind: ImportItemKind, name: string) => (choice: Choice) =>
    setChoices((current) => ({ ...current, [key(kind, name)]: choice }));

  if (result) {
    const created = [...result.createdAutomations, ...result.replacedAutomations];
    return (
      <Modal
        title="Importação concluída"
        onClose={onClose}
        actions={
          <Button variant="primary" onClick={onClose}>
            Fechar
          </Button>
        }
      >
        <Stack $gap={8}>
          {created.map((item) => (
            <div key={item.id}>
              <Link to={`/automations/${item.id}`} onClick={onClose}>
                {item.name}
              </Link>{' '}
              <Muted>(entra como rascunho; confira as pendências antes de ativar)</Muted>
            </div>
          ))}
          {result.createdModelProfiles.length > 0 && (
            <Muted>Perfis criados: {result.createdModelProfiles.join(', ')}</Muted>
          )}
          {result.createdBoards.length > 0 && (
            <Muted>Quadros criados: {result.createdBoards.join(', ')}</Muted>
          )}
          {result.warnings.map((warning) => (
            <Warning key={warning}>{warning}</Warning>
          ))}
        </Stack>
      </Modal>
    );
  }

  return (
    <Modal
      title="Importar automações"
      onClose={onClose}
      wide
      actions={
        <>
          <Button onClick={onClose}>Cancelar</Button>
          {analysis ? (
            <Button variant="primary" loading={confirm.loading} onClick={handleConfirm}>
              Confirmar importação
            </Button>
          ) : (
            <Button
              variant="primary"
              loading={analyze.loading}
              disabled={!file}
              onClick={handleAnalyze}
            >
              Analisar arquivo
            </Button>
          )}
        </>
      }
    >
      <Stack $gap={12}>
        {!analysis && (
          <>
            <Muted>
              Escolha um arquivo <code>.noctua.json</code>. Nada é gravado antes de você revisar o
              que ele pede.
            </Muted>
            <FileInput
              type="file"
              accept=".json,application/json"
              onChange={(event) => setFile(event.target.files?.[0] ?? null)}
            />
            <FormError message={analyze.error} />
          </>
        )}

        {analysis && (
          <>
            <Row $wrap>
              <Chip>Formato v{analysis.formatVersion}</Chip>
              {analysis.author && <Chip>Autor: {analysis.author}</Chip>}
              {analysis.noctuaVersion && <Chip>Noctua {analysis.noctuaVersion}</Chip>}
            </Row>
            {analysis.warnings.map((warning) => (
              <Warning key={warning}>{warning}</Warning>
            ))}

            {analysis.automations.map((automation) => (
              <Block key={automation.name}>
                <strong>{automation.name}</strong>
                {automation.description && <Muted>{automation.description}</Muted>}
                {automation.unrestrictedSteps.length > 0 && (
                  <Danger>
                    Etapas no modo "sem restrições": {automation.unrestrictedSteps.join(', ')}. Elas
                    podem fazer qualquer coisa na sua máquina.
                  </Danger>
                )}
                {automation.pendencies.length > 0 && (
                  <Warning>
                    Pendências ao importar:{' '}
                    {automation.pendencies
                      .map(
                        (p) =>
                          `${p.kind === 'Workspace' ? 'espaço de trabalho' : 'segredo'} ${p.key}`,
                      )
                      .join(', ')}
                  </Warning>
                )}
                {automation.steps.map((step) => (
                  <div key={step.key}>
                    <Row $wrap $gap={6}>
                      <strong>{step.name}</strong>
                      <Chip tone="info">{actionTypes[step.actionType].label}</Chip>
                      {step.modelProfile && <Chip>{step.modelProfile}</Chip>}
                      {step.workspace && <Chip>{step.workspace}</Chip>}
                      {step.permissions.writeFiles && <Chip tone="warn">Escreve arquivos</Chip>}
                      {step.permissions.deleteFiles && <Chip tone="err">Apaga arquivos</Chip>}
                      {step.permissions.webAccess && <Chip tone="warn">Acessa a web</Chip>}
                      {step.permissions.pushCode && <Chip tone="warn">Envia código</Chip>}
                      {step.unrestricted && <Chip tone="err">Sem restrições</Chip>}
                    </Row>
                    <Instruction>{step.instruction}</Instruction>
                  </div>
                ))}
                {automation.allowedCommands.length > 0 && (
                  <Muted>Comandos liberados: {automation.allowedCommands.join(', ')}</Muted>
                )}
                {automation.allowedSites.length > 0 && (
                  <Muted>Sites liberados: {automation.allowedSites.join(', ')}</Muted>
                )}
                {automation.mcpServers.length > 0 && (
                  <Muted>Integrações (MCP): {automation.mcpServers.join(', ')}</Muted>
                )}
                {automation.triggers.length > 0 && (
                  <Muted>
                    Gatilhos: {automation.triggers.map((t) => t.description).join('; ')}
                  </Muted>
                )}
                {automation.conflict && choices[key('Automation', automation.name)] && (
                  <ConflictChoice
                    conflict={automation.conflict}
                    choice={choices[key('Automation', automation.name)]}
                    onChange={setChoice('Automation', automation.name)}
                  />
                )}
                {automation.warnings.map((warning) => (
                  <Warning key={warning}>{warning}</Warning>
                ))}
              </Block>
            ))}

            {analysis.modelProfiles.map((profile) => (
              <Block key={profile.name}>
                <strong>Perfil de modelo: {profile.name}</strong>
                <Muted>
                  {profile.model}
                  {profile.fallbackModel ? ` → reserva ${profile.fallbackModel}` : ''}
                </Muted>
                {profile.conflict && choices[key('ModelProfile', profile.name)] && (
                  <ConflictChoice
                    conflict={profile.conflict}
                    choice={choices[key('ModelProfile', profile.name)]}
                    onChange={setChoice('ModelProfile', profile.name)}
                  />
                )}
              </Block>
            ))}

            {analysis.boards.map((board) => (
              <Block key={board.name}>
                <strong>Quadro: {board.name}</strong>
                <Muted>Colunas: {board.columns.join(', ')}</Muted>
                {board.conflict && choices[key('Board', board.name)] && (
                  <ConflictChoice
                    conflict={board.conflict}
                    choice={choices[key('Board', board.name)]}
                    onChange={setChoice('Board', board.name)}
                  />
                )}
              </Block>
            ))}
            <FormError message={confirm.error} />
          </>
        )}
      </Stack>
    </Modal>
  );
}
