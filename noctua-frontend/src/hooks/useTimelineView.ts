import { useCallback, useState } from 'react';

export type TimelineView = 'detailed' | 'simple';

const STORAGE_KEY = 'noctua:run-timeline';

function read(): TimelineView {
  try {
    return localStorage.getItem(STORAGE_KEY) === 'simple' ? 'simple' : 'detailed';
  } catch {
    return 'detailed';
  }
}

// Qual versão da linha do tempo a pessoa prefere ver; a escolha fica salva neste navegador. O padrão é a detalhada.
export function useTimelineView() {
  const [view, setView] = useState<TimelineView>(read);

  const change = useCallback((next: TimelineView) => {
    setView(next);
    try {
      localStorage.setItem(STORAGE_KEY, next);
    } catch {
      // Só deixa de lembrar a escolha.
    }
  }, []);

  return [view, change] as const;
}
