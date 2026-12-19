import { createContext, useCallback, useContext, useMemo, useState, type ReactNode } from 'react';
import { useFetch } from '../hooks/useFetch';
import { extractApiError } from '../utils/apiError';
import {
  instanceService,
  type ClaudeUsage,
  type GitProfile,
  type InstanceStatusResponse,
} from '../services/instance/instanceService';
import type { QueueStatus } from '../types/realtime';
import { useOnReconnect, useRealtimeEvent } from './RealtimeContext';

interface InstanceContextValue {
  status: InstanceStatusResponse | null;
  queue: QueueStatus | null;
  loading: boolean;
  error: string | null;
  reload: () => void;
  usage: ClaudeUsage | null;
  gitProfile: GitProfile | null;
  refreshingUsage: boolean;
  usageError: string | null;
  refreshUsage: () => Promise<void>;
}

const InstanceContext = createContext<InstanceContextValue | null>(null);

// Status do Claude Code e da fila (rodapé da sidebar); a fila é atualizada por QueueStatusChanged.
export function InstanceProvider({ children }: { children: ReactNode }) {
  const { data, loading, error, refresh } = useFetch(() => instanceService.getStatus(), []);
  const [liveQueue, setLiveQueue] = useState<QueueStatus | null>(null);
  const usageFetch = useFetch(() => instanceService.getClaudeUsage(), []);
  const gitFetch = useFetch(() => instanceService.getGitProfile(), []);
  const [refreshingUsage, setRefreshingUsage] = useState(false);
  const [usageError, setUsageError] = useState<string | null>(null);

  // Uma execução que começa ou termina é uma chamada ao Claude: o uso do plano pode ter mudado (só lê, não gasta uso).
  useRealtimeEvent('QueueStatusChanged', (queue) => {
    setLiveQueue(queue);
    usageFetch.refresh();
  });
  useOnReconnect(() => {
    setLiveQueue(null);
    refresh();
    usageFetch.refresh();
  });

  const { setData: setUsage } = usageFetch;
  const refreshUsage = useCallback(async () => {
    setRefreshingUsage(true);
    setUsageError(null);
    try {
      setUsage(await instanceService.refreshClaudeUsage());
    } catch (err) {
      setUsageError(extractApiError(err));
    } finally {
      setRefreshingUsage(false);
    }
  }, [setUsage]);

  const reload = useCallback(() => {
    setLiveQueue(null);
    refresh();
  }, [refresh]);

  const value = useMemo(
    () => ({
      status: data,
      queue: liveQueue ?? data?.queue ?? null,
      loading,
      error,
      reload,
      usage: usageFetch.data,
      gitProfile: gitFetch.data,
      refreshingUsage,
      usageError,
      refreshUsage,
    }),
    [
      data,
      liveQueue,
      loading,
      error,
      reload,
      usageFetch.data,
      gitFetch.data,
      refreshingUsage,
      usageError,
      refreshUsage,
    ],
  );

  return <InstanceContext.Provider value={value}>{children}</InstanceContext.Provider>;
}

// Para componentes que também rodam fora do provedor (formulários reutilizados): sem estado, devolve nulo.
export function useOperatingSystem(): string | null {
  return useContext(InstanceContext)?.status?.operatingSystem ?? null;
}

export function useInstance() {
  const ctx = useContext(InstanceContext);
  if (!ctx) throw new Error('useInstance deve ser usado dentro de InstanceProvider');
  return ctx;
}
