import { useCallback, useRef, useState } from 'react';
import { extractApiError, extractApiMessages } from '../utils/apiError';

// Base dos hooks de mutação: { execute, loading, error }. `execute` devolve null quando falha;
// `errors` traz todas as mensagens (validação por campo) para listar na tela.
export function useMutation<A extends unknown[], R>(action: (...args: A) => Promise<R>) {
  const [loading, setLoading] = useState(false);
  const [error, setError] = useState<string | null>(null);
  const [errors, setErrors] = useState<string[]>([]);
  const lastErrors = useRef<string[]>([]);

  const execute = useCallback(
    async (...args: A): Promise<R | null> => {
      setLoading(true);
      setError(null);
      setErrors([]);
      lastErrors.current = [];
      try {
        return await action(...args);
      } catch (err) {
        setError(extractApiError(err));
        lastErrors.current = extractApiMessages(err);
        setErrors(lastErrors.current);
        return null;
      } finally {
        setLoading(false);
      }
    },
    // eslint-disable-next-line react-hooks/exhaustive-deps
    [action],
  );

  const reset = useCallback(() => {
    setError(null);
    setErrors([]);
    lastErrors.current = [];
  }, []);

  // As mensagens da última falha, lidas logo após o `await execute(...)` (o estado ainda não renderizou).
  const getErrors = useCallback(() => lastErrors.current, []);

  return { execute, loading, error, errors, getErrors, reset };
}
