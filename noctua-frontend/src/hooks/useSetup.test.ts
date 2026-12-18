import { act, renderHook } from '@testing-library/react';
import { beforeEach, describe, expect, it, vi } from 'vitest';
import { useSetup } from './useSetup';
import { getToken } from '../services/api/api';
import { instanceService } from '../services/instance/instanceService';

vi.mock('../services/instance/instanceService', () => ({
  instanceService: { startSession: vi.fn() },
}));

const service = vi.mocked(instanceService);

describe('useSetup', () => {
  beforeEach(() => {
    localStorage.clear();
    vi.resetAllMocks();
  });

  it('pede o token à instância e o guarda neste navegador', async () => {
    service.startSession.mockResolvedValue({ token: 'nct_novo' });
    const { result } = renderHook(() => useSetup());

    let ok = false;
    await act(async () => {
      ok = await result.current.start();
    });

    expect(ok).toBe(true);
    expect(getToken()).toBe('nct_novo');
    expect(result.current.working).toBe(false);
    expect(result.current.error).toBeNull();
  });

  it('mostra o erro e não guarda token quando a instância recusa', async () => {
    service.startSession.mockRejectedValue(new Error('403'));
    const { result } = renderHook(() => useSetup());

    let ok = true;
    await act(async () => {
      ok = await result.current.start();
    });

    expect(ok).toBe(false);
    expect(getToken()).toBeNull();
    expect(result.current.error).not.toBeNull();
    expect(result.current.working).toBe(false);
  });
});
