import { useCallback, useEffect, useState } from 'react';
import { removeToken, setToken } from '../services/api/api';
import { instanceService } from '../services/instance/instanceService';
import { extractApiError } from '../utils/apiError';

export const TOKEN_PREFIX = 'nct_';

// Primeiro acesso: descobre se a instância já foi configurada e obtém/valida o token local.
export function useSetup() {
  const [configured, setConfigured] = useState<boolean | null>(null);
  const [loading, setLoading] = useState(true);
  const [working, setWorking] = useState(false);
  const [error, setError] = useState<string | null>(null);

  const load = useCallback(async () => {
    setLoading(true);
    setError(null);
    try {
      const status = await instanceService.getPublicStatus();
      setConfigured(status.configured);
    } catch (err) {
      setError(extractApiError(err));
    } finally {
      setLoading(false);
    }
  }, []);

  useEffect(() => {
    load();
  }, [load]);

  // Instância nova: gera o token e já o guarda neste navegador.
  async function configure(): Promise<string | null> {
    setWorking(true);
    setError(null);
    try {
      const { token } = await instanceService.setup();
      setToken(token);
      return token;
    } catch (err) {
      setError(extractApiError(err));
      return null;
    } finally {
      setWorking(false);
    }
  }

  // Token perdido: apaga o antigo e já gera um novo, sem passar pelo terminal.
  async function recover(): Promise<string | null> {
    setWorking(true);
    setError(null);
    try {
      await instanceService.resetToken();
      removeToken();
      // Se gerar o novo falhar, a instância fica sem token: a tela oferece a configuração inicial.
      setConfigured(false);
      const { token } = await instanceService.setup();
      setToken(token);
      setConfigured(true);
      return token;
    } catch (err) {
      setError(extractApiError(err));
      return null;
    } finally {
      setWorking(false);
    }
  }

  // Instância já configurada: guarda o token informado e confere com uma chamada autenticada.
  async function connect(token: string): Promise<boolean> {
    const trimmed = token.trim();
    if (!trimmed.startsWith(TOKEN_PREFIX)) {
      setError(`O token começa com "${TOKEN_PREFIX}".`);
      return false;
    }
    setWorking(true);
    setError(null);
    setToken(trimmed);
    try {
      await instanceService.checkAccess();
      return true;
    } catch (err) {
      removeToken();
      setError(extractApiError(err));
      return false;
    } finally {
      setWorking(false);
    }
  }

  return { configured, loading, working, error, configure, recover, connect, reload: load };
}
