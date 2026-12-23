import { useCallback } from 'react';
import { assistantService } from '../services/assistant/assistantService';
import { useFetch } from './useFetch';
import { useMutation } from './useMutation';

// A lista de conversas gravadas (RN-I14), da mais recente para a mais antiga.
export function useAssistantConversations() {
  const { data, loading, error, reload, refresh } = useFetch(() => assistantService.list(), []);
  const rename = useMutation(
    useCallback((id: string, title: string) => assistantService.rename(id, title), []),
  );
  const remove = useMutation(useCallback((id: string) => assistantService.remove(id), []));

  return { conversations: data ?? [], loading, error, reload, refresh, rename, remove };
}
