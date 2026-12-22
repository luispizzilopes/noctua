import { describe, expect, it } from 'vitest';
import type { PermissionSet } from '../types/automation';
import { stepHasExternalEffect } from './stepEffects';

const READ_ONLY: PermissionSet = {
  writeFiles: false,
  deleteFiles: false,
  webAccess: true,
  allowedSites: [],
  allowedCommands: [],
  allowedMcpServers: [],
  pushCode: false,
};

describe('stepHasExternalEffect', () => {
  it('pesquisa na web e livre, sem permissões próprias, não têm efeito', () => {
    expect(stepHasExternalEffect({ actionType: 'WebResearch' })).toBe(false);
    expect(stepHasExternalEffect({ actionType: 'Free' })).toBe(false);
  });

  it('tipos que escrevem por padrão têm efeito', () => {
    for (const actionType of ['Files', 'Code', 'Planning', 'DataCollection'] as const)
      expect(stepHasExternalEffect({ actionType })).toBe(true);
  });

  it('e-mail e modo sem restrições sempre têm efeito', () => {
    expect(stepHasExternalEffect({ actionType: 'Email' })).toBe(true);
    expect(stepHasExternalEffect({ actionType: 'Free', unrestricted: true })).toBe(true);
  });

  it('com permissões próprias, vale o que foi liberado', () => {
    expect(stepHasExternalEffect({ actionType: 'Code', permissions: READ_ONLY })).toBe(false);
    for (const patch of [
      { writeFiles: true },
      { deleteFiles: true },
      { pushCode: true },
      { allowedCommands: ['git'] },
      { allowedMcpServers: ['Google Sheets'] },
    ])
      expect(
        stepHasExternalEffect({ actionType: 'Free', permissions: { ...READ_ONLY, ...patch } }),
      ).toBe(true);
  });
});
