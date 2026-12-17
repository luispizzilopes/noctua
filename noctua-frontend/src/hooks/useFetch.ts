import { useCallback, useEffect, useRef, useState, type DependencyList } from 'react';
import { extractApiError } from '../utils/apiError';

// Base dos hooks de leitura: { data, loading, error, reload }. `refresh` recarrega sem piscar
// o carregando (usado quando um evento do hub avisa que algo mudou).
export function useFetch<T>(fetcher: () => Promise<T>, deps: DependencyList) {
  const [data, setData] = useState<T | null>(null);
  const [loading, setLoading] = useState(true);
  const [error, setError] = useState<string | null>(null);
  const latest = useRef(0);

  const run = useCallback(async (silent: boolean) => {
    const id = ++latest.current;
    if (!silent) setLoading(true);
    setError(null);
    try {
      const result = await fetcher();
      if (id === latest.current) setData(result);
    } catch (err) {
      if (id === latest.current) setError(extractApiError(err));
    } finally {
      if (id === latest.current) setLoading(false);
    }
    // eslint-disable-next-line react-hooks/exhaustive-deps
  }, deps);

  useEffect(() => {
    run(false);
  }, [run]);

  const reload = useCallback(() => run(false), [run]);
  const refresh = useCallback(() => run(true), [run]);

  return { data, loading, error, reload, refresh, setData };
}
