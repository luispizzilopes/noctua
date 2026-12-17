import { act, renderHook, waitFor } from '@testing-library/react';
import { beforeEach, describe, expect, it, vi } from 'vitest';
import { useSetup } from './useSetup';
import { getToken } from '../services/api/api';
import { instanceService } from '../services/instance/instanceService';

vi.mock('../services/instance/instanceService', () => ({
  instanceService: { getPublicStatus: vi.fn(), setup: vi.fn(), checkAccess: vi.fn() },
}));

const service = vi.mocked(instanceService);

describe('useSetup', () => {
  beforeEach(() => {
    localStorage.clear();
    vi.resetAllMocks();
    service.getPublicStatus.mockResolvedValue({ configured: true });
  });

  it('informa se a instância já foi configurada', async () => {
    const { result } = renderHook(() => useSetup());
    await waitFor(() => expect(result.current.loading).toBe(false));
    expect(result.current.configured).toBe(true);
  });

  it('guarda o token gerado na configuração inicial', async () => {
    service.getPublicStatus.mockResolvedValue({ configured: false });
    service.setup.mockResolvedValue({ token: 'nct_novo' });
    const { result } = renderHook(() => useSetup());
    await waitFor(() => expect(result.current.loading).toBe(false));

    await act(() => result.current.configure());

    expect(getToken()).toBe('nct_novo');
  });

  it('recusa token sem o prefixo nct_ sem chamar a API', async () => {
    const { result } = renderHook(() => useSetup());
    await waitFor(() => expect(result.current.loading).toBe(false));

    let ok = true;
    await act(async () => {
      ok = await result.current.connect('abc');
    });

    expect(ok).toBe(false);
    expect(service.checkAccess).not.toHaveBeenCalled();
    expect(result.current.error).toMatch(/nct_/);
  });

  it('remove o token quando a API o recusa', async () => {
    service.checkAccess.mockRejectedValue(new Error('401'));
    const { result } = renderHook(() => useSetup());
    await waitFor(() => expect(result.current.loading).toBe(false));

    await act(async () => {
      await result.current.connect('nct_errado');
    });

    expect(getToken()).toBeNull();
  });

  it('mantém o token quando a API o aceita', async () => {
    service.checkAccess.mockResolvedValue();
    const { result } = renderHook(() => useSetup());
    await waitFor(() => expect(result.current.loading).toBe(false));

    await act(async () => {
      await result.current.connect(' nct_certo ');
    });

    expect(getToken()).toBe('nct_certo');
  });
});
