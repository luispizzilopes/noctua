import { useCallback, useEffect, useRef, useState } from 'react';
import { useOnReconnect, useRealtimeEvent } from '../contexts/RealtimeContext';
import { runService } from '../services/run/runService';
import type { LogEntry } from '../types/run';
import { extractApiError } from '../utils/apiError';
import { firstPageToLoad, LOG_PAGE_SIZE, mergeEntries } from '../utils/runLog';

// Log da execução: carga inicial por REST (só as linhas mais recentes, se for enorme) + linhas ao vivo
// (RunLogAppended), com buffer limitado e "carregar anteriores" (RN-E01).
export function useRunLiveLog(runId: string) {
  const [entries, setEntries] = useState<LogEntry[]>([]);
  const [loading, setLoading] = useState(true);
  const [error, setError] = useState<string | null>(null);
  const [earlierPage, setEarlierPage] = useState(1); // próxima página a carregar para trás (1 = não há mais)
  const [trimmed, setTrimmed] = useState(false);
  const latest = useRef(0);

  const load = useCallback(async () => {
    const id = ++latest.current;
    setLoading(true);
    setError(null);
    try {
      const probe = await runService.getLog(runId, 1, LOG_PAGE_SIZE);
      const start = firstPageToLoad(probe.totalCount);
      const pages = [];
      for (let page = start; page <= probe.totalPages; page++) {
        pages.push(page === 1 ? probe : await runService.getLog(runId, page, LOG_PAGE_SIZE));
      }
      if (id !== latest.current) return;
      setEntries(pages.flatMap((page) => page.items));
      setEarlierPage(start - 1);
      setTrimmed(false);
    } catch (err) {
      if (id === latest.current) setError(extractApiError(err));
    } finally {
      if (id === latest.current) setLoading(false);
    }
  }, [runId]);

  useEffect(() => {
    setEntries([]);
    load();
  }, [load]);

  useRealtimeEvent('RunLogAppended', (event) => {
    if (event.runId !== runId) return;
    const incoming: LogEntry[] = event.entries.map((entry) => ({
      timestamp: entry.timestamp,
      stepRunId: event.stepRunId,
      attempt: entry.attempt,
      type: entry.type,
      payload: (entry.payload ?? {}) as Record<string, unknown>,
    }));
    setEntries((current) => {
      const result = mergeEntries(current, incoming);
      if (result.trimmed) setTrimmed(true);
      return result.entries;
    });
  });

  // Eventos podem ter sido perdidos durante a queda: recarrega.
  useOnReconnect(load);

  const loadEarlier = useCallback(async () => {
    if (earlierPage < 1) return;
    try {
      const page = await runService.getLog(runId, earlierPage, LOG_PAGE_SIZE);
      setEntries((current) => mergeEntries(page.items, current, Number.MAX_SAFE_INTEGER).entries);
      setEarlierPage(earlierPage - 1);
    } catch (err) {
      setError(extractApiError(err));
    }
  }, [runId, earlierPage]);

  return {
    entries,
    loading,
    error,
    hasEarlier: earlierPage >= 1,
    trimmed,
    loadEarlier,
    reload: load,
  };
}
