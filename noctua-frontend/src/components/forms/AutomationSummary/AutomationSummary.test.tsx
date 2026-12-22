import { render, screen } from '@testing-library/react';
import { describe, expect, it } from 'vitest';
import type { ImportAutomationSummary } from '../../../services/portability/portabilityService';
import { emptyHttp } from '../../../types/automation';
import { AutomationSummary } from './AutomationSummary';

const permissions = {
  readFiles: true,
  writeFiles: false,
  deleteFiles: false,
  webAccess: false,
  allowedSites: [],
  allowedCommands: [],
  allowedMcpServers: [],
  pushCode: false,
};

function summary(http: ImportAutomationSummary['steps'][number]['http']): ImportAutomationSummary {
  return {
    name: 'Deploy',
    description: null,
    tags: [],
    variables: [],
    modelProfile: null,
    destination: null,
    steps: [
      {
        key: 'deploy',
        name: 'Disparar deploy',
        actionType: 'Http',
        instruction: '',
        modelProfile: null,
        workspace: null,
        permissions,
        unrestricted: false,
        optional: false,
        repeats: false,
        links: 0,
        http,
      },
    ],
    triggers: [],
    pendencies: [],
    allowedCommands: [],
    allowedSites: [],
    mcpServers: [],
    unrestrictedSteps: [],
    conflict: null,
    warnings: [],
  } as unknown as ImportAutomationSummary;
}

describe('AutomationSummary com etapa HTTP', () => {
  it('mostra método, URL, headers e body para a pessoa revisar, com segredos só por nome', () => {
    render(
      <AutomationSummary
        automation={summary({
          ...emptyHttp(),
          method: 'Post',
          url: 'https://api.exemplo.com/deploy',
          headers: [{ name: 'Authorization', value: 'Bearer {segredos.API_TOKEN}' }],
          body: { kind: 'Json', text: '{"ref":"main"}' },
        })}
      />,
    );

    const request = screen.getByLabelText('Requisição de Disparar deploy').textContent!;
    expect(request).toContain('POST https://api.exemplo.com/deploy');
    expect(request).toContain('Authorization: Bearer {segredos.API_TOKEN}');
    expect(request).toContain('{"ref":"main"}');
  });

  it('avisa quando a validação de TLS está desligada', () => {
    render(
      <AutomationSummary
        automation={summary({ ...emptyHttp(), url: 'https://x.com', verifyTls: false })}
      />,
    );

    expect(screen.getByLabelText('Requisição de Disparar deploy').textContent).toContain(
      'TLS está desligada',
    );
  });
});
