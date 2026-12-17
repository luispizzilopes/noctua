import { createContext, useCallback, useContext, useMemo, useState, type ReactNode } from 'react';
import { useFetch } from '../hooks/useFetch';
import { instanceService, type InstanceStatusResponse } from '../services/instance/instanceService';
import type { QueueStatus } from '../types/realtime';
import { useOnReconnect, useRealtimeEvent } from './RealtimeContext';

interface InstanceContextValue {
  status: InstanceStatusResponse | null;
  queue: QueueStatus | null;
  loading: boolean;
  error: string | null;
  reload: () => void;
}

const InstanceContext = createContext<InstanceContextValue | null>(null);

// Status do Claude Code e da fila (rodapé da sidebar); a fila é atualizada por QueueStatusChanged.
export function InstanceProvider({ children }: { children: ReactNode }) {
  const { data, loading, error, refresh } = useFetch(() => instanceService.getStatus(), []);
  const [liveQueue, setLiveQueue] = useState<QueueStatus | null>(null);

  useRealtimeEvent('QueueStatusChanged', setLiveQueue);
  useOnReconnect(() => {
    setLiveQueue(null);
    refresh();
  });

  const reload = useCallback(() => {
    setLiveQueue(null);
    refresh();
  }, [refresh]);

  const value = useMemo(
    () => ({ status: data, queue: liveQueue ?? data?.queue ?? null, loading, error, reload }),
    [data, liveQueue, loading, error, reload],
  );

  return <InstanceContext.Provider value={value}>{children}</InstanceContext.Provider>;
}

export function useInstance() {
  const ctx = useContext(InstanceContext);
  if (!ctx) throw new Error('useInstance deve ser usado dentro de InstanceProvider');
  return ctx;
}
