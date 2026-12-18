import { useCallback, useState } from 'react';
import { setToken } from '../services/api/api';
import { instanceService } from '../services/instance/instanceService';
import { extractApiError } from '../utils/apiError';

// Sem token neste navegador (primeiro acesso, dados do site apagados, token recusado): pede um à instância local e o guarda.
export function useSetup() {
  const [working, setWorking] = useState(true);
  const [error, setError] = useState<string | null>(null);

  const start = useCallback(async (): Promise<boolean> => {
    setWorking(true);
    setError(null);
    try {
      const { token } = await instanceService.startSession();
      setToken(token);
      return true;
    } catch (err) {
      setError(extractApiError(err));
      return false;
    } finally {
      setWorking(false);
    }
  }, []);

  return { working, error, start };
}
