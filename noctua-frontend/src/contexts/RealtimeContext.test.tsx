import { act, renderHook, waitFor } from '@testing-library/react';
import { type ReactNode } from 'react';
import { beforeEach, describe, expect, it, vi } from 'vitest';
import { FakeHubConnection } from '../test/fakeHub';
import { RealtimeProvider, useOnReconnect, useRealtime, useRealtimeEvent } from './RealtimeContext';

const hub = vi.hoisted(() => ({ current: null as unknown }));
vi.mock('../services/realtime/hub', () => ({ createHubConnection: () => hub.current }));
vi.mock('../services/instance/instanceService', () => ({
  instanceService: { checkAccess: vi.fn().mockResolvedValue(undefined) },
}));

const wrapper = ({ children }: { children: ReactNode }) => (
  <RealtimeProvider>{children}</RealtimeProvider>
);

describe('RealtimeContext', () => {
  let fake: FakeHubConnection;

  beforeEach(() => {
    fake = new FakeHubConnection();
    hub.current = fake;
  });

  it('conecta e informa o estado', async () => {
    const { result } = renderHook(() => useRealtime(), { wrapper });
    await waitFor(() => expect(result.current.status).toBe('connected'));
  });

  it('entrega eventos do hub a quem assinou', async () => {
    const received = vi.fn();
    const { result } = renderHook(
      () => {
        useRealtimeEvent('RunStateChanged', received);
        return useRealtime();
      },
      { wrapper },
    );
    await waitFor(() => expect(result.current.status).toBe('connected'));

    act(() =>
      fake.emit('RunStateChanged', {
        runId: 'r1',
        automationId: 'a1',
        from: 'Queued',
        to: 'Running',
      }),
    );

    expect(received).toHaveBeenCalledWith({
      runId: 'r1',
      automationId: 'a1',
      from: 'Queued',
      to: 'Running',
    });
  });

  it('deixa de entregar depois que o componente sai', async () => {
    const received = vi.fn();
    const { result, unmount } = renderHook(
      () => {
        useRealtimeEvent('QueueStatusChanged', received);
        return useRealtime();
      },
      { wrapper },
    );
    await waitFor(() => expect(result.current.status).toBe('connected'));
    unmount();
    fake.emit('QueueStatusChanged', {});
    expect(received).not.toHaveBeenCalled();
  });

  it('mostra reconectando e recarrega ao voltar', async () => {
    const reload = vi.fn();
    const { result } = renderHook(
      () => {
        useOnReconnect(reload);
        return useRealtime();
      },
      { wrapper },
    );
    await waitFor(() => expect(result.current.status).toBe('connected'));
    expect(reload).not.toHaveBeenCalled();

    act(() => fake.simulateReconnecting());
    expect(result.current.status).toBe('reconnecting');

    act(() => fake.simulateReconnected());
    expect(result.current.status).toBe('connected');
    expect(reload).toHaveBeenCalledTimes(1);
  });
});
