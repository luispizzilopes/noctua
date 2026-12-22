import { renderHook, act } from '@testing-library/react';
import { AxiosError, type AxiosResponse } from 'axios';
import { describe, expect, it, vi } from 'vitest';
import { automationService } from '../services/automation/automationService';
import { useSaveAutomation } from './useAutomation';

vi.mock('../services/automation/automationService', () => ({
  automationService: { update: vi.fn(), create: vi.fn() },
}));

function badRequest(errors: Record<string, string[]>) {
  return new AxiosError('400', 'ERR_BAD_REQUEST', undefined, undefined, {
    status: 400,
    data: { title: 'Um ou mais campos são inválidos.', errors },
  } as AxiosResponse);
}

describe('useSaveAutomation', () => {
  it('guarda os erros da API por caminho do campo, com extractApiError nas mensagens', async () => {
    vi.mocked(automationService.update).mockRejectedValue(
      badRequest({
        'steps[1].http.url': ['Só os esquemas http e https são aceitos na URL.'],
        'steps[1].http': [
          'A etapa "Usar" referencia o campo "nada" de "Criar", que ela não produz.',
        ],
      }),
    );
    const { result } = renderHook(() => useSaveAutomation());

    let saved: unknown;
    await act(async () => {
      saved = await result.current.execute('id-1', { name: 'A' });
    });

    expect(saved).toBeNull();
    expect(result.current.fieldErrors).toEqual({
      'steps[1].http.url': 'Só os esquemas http e https são aceitos na URL.',
      'steps[1].http': 'A etapa "Usar" referencia o campo "nada" de "Criar", que ela não produz.',
    });
    expect(result.current.errors).toHaveLength(2);
    expect(result.current.error).toContain('referencia o campo "nada"');
  });

  it('limpa os erros de campo na gravação seguinte', async () => {
    vi.mocked(automationService.update).mockRejectedValueOnce(
      badRequest({ 'steps[0].http.url': ['Ruim.'] }),
    );
    vi.mocked(automationService.update).mockResolvedValueOnce({ id: 'id-1' } as never);
    const { result } = renderHook(() => useSaveAutomation());

    await act(async () => void (await result.current.execute('id-1', { name: 'A' })));
    expect(Object.keys(result.current.fieldErrors)).toEqual(['steps[0].http.url']);

    await act(async () => void (await result.current.execute('id-1', { name: 'A' })));
    expect(result.current.fieldErrors).toEqual({});
  });
});
