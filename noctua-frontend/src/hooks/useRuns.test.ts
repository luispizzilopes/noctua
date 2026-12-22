import { act, renderHook } from '@testing-library/react';
import { AxiosError, type AxiosResponse } from 'axios';
import { beforeEach, describe, expect, it, vi } from 'vitest';
import { runService } from '../services/run/runService';
import type { RunResponse } from '../types/run';
import { useRunActions } from './useRuns';

vi.mock('../services/run/runService', () => ({
  runService: { extendApproval: vi.fn() },
}));

const service = vi.mocked(runService);

function problem(status: number, detail: string) {
  const error = new AxiosError('falhou');
  error.response = {
    status,
    data: { title: 'Run.ApprovalExtensionLimitReached', detail },
  } as AxiosResponse;
  return error;
}

describe('useRunActions.extendApproval', () => {
  beforeEach(() => vi.resetAllMocks());

  it('prorroga e devolve a execução atualizada', async () => {
    service.extendApproval.mockResolvedValue({ id: 'r1' } as RunResponse);
    const { result } = renderHook(() => useRunActions());

    let run: RunResponse | null = null;
    await act(async () => {
      run = await result.current.extendApproval.execute('r1', 60);
    });

    expect(service.extendApproval).toHaveBeenCalledWith('r1', 60);
    expect(run).toEqual({ id: 'r1' });
    expect(result.current.extendApproval.error).toBeNull();
  });

  it('mostra a mensagem do backend quando o limite de prorrogações foi atingido', async () => {
    service.extendApproval.mockRejectedValue(
      problem(
        409,
        'O prazo dessa aprovação já foi prorrogado 3 vez(es), o limite. Aprove ou rejeite.',
      ),
    );
    const { result } = renderHook(() => useRunActions());

    let run: RunResponse | null = {} as RunResponse;
    await act(async () => {
      run = await result.current.extendApproval.execute('r1', 60);
    });

    expect(run).toBeNull();
    expect(result.current.extendApproval.error).toBe(
      'O prazo dessa aprovação já foi prorrogado 3 vez(es), o limite. Aprove ou rejeite.',
    );
  });
});
