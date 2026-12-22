import { act, renderHook, waitFor } from '@testing-library/react';
import { beforeEach, describe, expect, it, vi } from 'vitest';
import {
  automationService,
  type AutomationResponse,
} from '../services/automation/automationService';
import { emptyDocument } from '../utils/automationDraft';
import { useAutomationEditor } from './useAutomationEditor';

vi.mock('../services/automation/automationService', () => ({
  automationService: { getById: vi.fn(), create: vi.fn(), update: vi.fn() },
}));

const service = vi.mocked(automationService);

function response(name: string, version = 1): AutomationResponse {
  return {
    id: 'a1',
    status: 'Draft',
    currentVersion: version,
    everActivated: false,
    hasUnrestrictedStep: false,
    createdAtUtc: '',
    updatedAtUtc: '',
    definition: { ...emptyDocument(), name },
    activationProblems: [],
    pendencies: [],
    folderId: null,
  };
}

describe('useAutomationEditor', () => {
  beforeEach(() => vi.resetAllMocks());

  it('marca como alterado só depois de editar e limpa ao salvar', async () => {
    service.getById.mockResolvedValue(response('Original'));
    service.update.mockImplementation(async (_id, document) => ({ ...response(document.name, 2) }));
    const { result } = renderHook(() => useAutomationEditor('a1'));
    await waitFor(() => expect(result.current.loading).toBe(false));
    expect(result.current.draft.name).toBe('Original');
    expect(result.current.dirty).toBe(false);

    act(() => result.current.update({ name: 'Novo nome' }));
    expect(result.current.dirty).toBe(true);

    await act(async () => {
      await result.current.saveDraft();
    });

    expect(service.update).toHaveBeenCalledWith(
      'a1',
      expect.objectContaining({ name: 'Novo nome' }),
    );
    expect(result.current.dirty).toBe(false);
  });

  it('cria quando não há id e começa limpo', async () => {
    service.create.mockResolvedValue(response('Criada'));
    const { result } = renderHook(() => useAutomationEditor(undefined));
    await waitFor(() => expect(result.current.loading).toBe(false));
    expect(result.current.dirty).toBe(false);

    act(() => result.current.update({ name: 'Criada' }));
    await act(async () => {
      await result.current.saveDraft();
    });

    expect(service.create).toHaveBeenCalled();
    expect(service.getById).not.toHaveBeenCalled();
  });

  it('mantém o rascunho e os erros quando o salvamento falha', async () => {
    service.getById.mockResolvedValue(response('Original'));
    service.update.mockRejectedValue(new Error('falhou'));
    const { result } = renderHook(() => useAutomationEditor('a1'));
    await waitFor(() => expect(result.current.loading).toBe(false));
    act(() => result.current.update({ name: 'Editado' }));

    await act(async () => {
      await result.current.saveDraft();
    });

    expect(result.current.dirty).toBe(true);
    expect(result.current.saveErrors.length).toBeGreaterThan(0);
  });
});
