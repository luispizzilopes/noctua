import { act, renderHook, waitFor } from '@testing-library/react';
import { beforeEach, describe, expect, it, vi } from 'vitest';
import { runService } from '../services/run/runService';
import type { RunLogAppendedPayload } from '../types/realtime';
import type { LogEntry } from '../types/run';
import { useRunLiveLog } from './useRunLiveLog';

const realtime = vi.hoisted(() => ({
  handlers: new Map<string, (payload: unknown) => void>(),
  reconnect: [] as (() => void)[],
}));

vi.mock('../contexts/RealtimeContext', () => ({
  useRealtimeEvent: (event: string, handler: (payload: unknown) => void) => {
    realtime.handlers.set(event, handler);
  },
  useOnReconnect: (callback: () => void) => {
    realtime.reconnect = [callback];
  },
}));
vi.mock('../services/run/runService', () => ({ runService: { getLog: vi.fn() } }));

const service = vi.mocked(runService);

const entry = (n: number): LogEntry => ({
  timestamp: `2026-12-17T10:00:${String(n).padStart(2, '0')}Z`,
  stepRunId: 's1',
  attempt: 1,
  type: 'text',
  payload: { text: `linha ${n}` },
});

const page = (items: LogEntry[], totalCount = items.length) => ({
  items,
  totalCount,
  page: 1,
  pageSize: 100,
  totalPages: Math.max(1, Math.ceil(totalCount / 100)),
});

const live = (runId: string, n: number): RunLogAppendedPayload => ({
  runId,
  stepRunId: 's1',
  entries: [
    { timestamp: entry(n).timestamp, attempt: 1, type: 'text', payload: { text: `linha ${n}` } },
  ],
});

describe('useRunLiveLog', () => {
  beforeEach(() => {
    vi.resetAllMocks();
    realtime.handlers.clear();
  });

  it('carrega o log existente e acrescenta as linhas ao vivo sem duplicar', async () => {
    service.getLog.mockResolvedValue(page([entry(1), entry(2)]));
    const { result } = renderHook(() => useRunLiveLog('r1'));
    await waitFor(() => expect(result.current.loading).toBe(false));
    expect(result.current.entries).toHaveLength(2);

    act(() => realtime.handlers.get('RunLogAppended')?.(live('r1', 2))); // já carregada
    act(() => realtime.handlers.get('RunLogAppended')?.(live('r1', 3)));

    expect(result.current.entries.map((e) => e.payload.text)).toEqual([
      'linha 1',
      'linha 2',
      'linha 3',
    ]);
  });

  it('ignora eventos de outra execução', async () => {
    service.getLog.mockResolvedValue(page([entry(1)]));
    const { result } = renderHook(() => useRunLiveLog('r1'));
    await waitFor(() => expect(result.current.loading).toBe(false));

    act(() => realtime.handlers.get('RunLogAppended')?.(live('outra', 9)));

    expect(result.current.entries).toHaveLength(1);
  });

  it('com log enorme carrega só o fim e oferece carregar anteriores', async () => {
    // 5000 linhas: a carga começa na página 31 (as 2000 últimas)
    service.getLog.mockImplementation(async (_id, p = 1) => ({
      ...page([entry(p % 60)], 5000),
      page: p,
      totalPages: 50,
    }));
    const { result } = renderHook(() => useRunLiveLog('r1'));
    await waitFor(() => expect(result.current.loading).toBe(false));

    expect(service.getLog).toHaveBeenCalledWith('r1', 31, 100);
    expect(service.getLog).not.toHaveBeenCalledWith('r1', 2, 100);
    expect(result.current.hasEarlier).toBe(true);

    await act(() => result.current.loadEarlier());
    expect(service.getLog).toHaveBeenCalledWith('r1', 30, 100);
  });

  it('recarrega o log ao reconectar', async () => {
    service.getLog.mockResolvedValue(page([entry(1)]));
    const { result } = renderHook(() => useRunLiveLog('r1'));
    await waitFor(() => expect(result.current.loading).toBe(false));
    const calls = service.getLog.mock.calls.length;

    service.getLog.mockResolvedValue(page([entry(1), entry(2)]));
    await act(async () => realtime.reconnect[0]());

    await waitFor(() => expect(result.current.entries).toHaveLength(2));
    expect(service.getLog.mock.calls.length).toBeGreaterThan(calls);
  });
});
