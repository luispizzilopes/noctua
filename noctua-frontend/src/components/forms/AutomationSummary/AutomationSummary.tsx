import { type ReactNode } from 'react';
import { Chip, Muted, Row } from '../../common';
import { actionTypes } from '../../../data/actionTypes';
import type { StepHttp } from '../../../types/automation';
import type { ImportAutomationSummary } from '../../../services/portability/portabilityService';
import { Block, Danger, Instruction, Warning } from './AutomationSummary.styles';

// A requisição por inteiro, para a pessoa revisar antes de criar: método, URL, headers, query e body. Segredos aparecem como
// {segredos.NOME}; o valor nunca chega aqui.
function describeHttp(http: StepHttp): string {
  const lines = [`${http.method.toUpperCase()} ${http.url}`];
  for (const pair of http.query) lines.push(`?${pair.name}=${pair.value}`);
  for (const pair of http.headers) lines.push(`${pair.name}: ${pair.value}`);
  if (http.body?.kind === 'Form')
    for (const pair of http.body.form ?? []) lines.push(`${pair.name}=${pair.value}`);
  else if (http.body?.text) lines.push('', http.body.text);
  if (!http.verifyTls) lines.push('', 'ATENÇÃO: a validação do certificado TLS está desligada.');
  return lines.join('\n');
}

interface AutomationSummaryProps {
  automation: ImportAutomationSummary;
  // Espaço para o que cada tela acrescenta (escolha de conflito na importação, por exemplo).
  children?: ReactNode;
}

// Resumo para revisar uma automação antes de criá-la (RN-A14): etapas e instruções completas, permissões,
// comandos, sites, integrações, gatilhos e pendências. Usado na importação e no assistente.
export function AutomationSummary({ automation, children }: AutomationSummaryProps) {
  return (
    <Block>
      <strong>{automation.name}</strong>
      {automation.description && <Muted>{automation.description}</Muted>}
      {automation.unrestrictedSteps.length > 0 && (
        <Danger>
          Etapas no modo "sem restrições": {automation.unrestrictedSteps.join(', ')}. Elas podem
          fazer qualquer coisa na sua máquina.
        </Danger>
      )}
      {automation.pendencies.length > 0 && (
        <Warning>
          Pendências:{' '}
          {automation.pendencies
            .map((p) => `${p.kind === 'Workspace' ? 'espaço de trabalho' : 'segredo'} ${p.key}`)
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
          {step.http ? (
            <Instruction aria-label={`Requisição de ${step.name}`}>
              {describeHttp(step.http)}
            </Instruction>
          ) : (
            <Instruction>{step.instruction}</Instruction>
          )}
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
        <Muted>Gatilhos: {automation.triggers.map((t) => t.description).join('; ')}</Muted>
      )}
      {children}
      {automation.warnings.map((warning) => (
        <Warning key={warning}>{warning}</Warning>
      ))}
    </Block>
  );
}
