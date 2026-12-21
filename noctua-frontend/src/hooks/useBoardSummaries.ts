import { useCallback, useEffect, useMemo, useState } from 'react';
import { useOnReconnect, useRealtimeEvent } from '../contexts/RealtimeContext';
import { boardService, type BoardResponse } from '../services/board/boardService';

export interface BoardSummary {
  total: number;
  /** Quantos cartões há em cada coluna. */
  byColumn: Record<string, number>;
}

// Quantos cartões cada quadro tem e em que coluna estão, para a tela de quadros mostrar um Kanban em miniatura. O resumo é só
// um complemento: se um quadro não carregar, ele aparece sem contagem. Atualiza ao vivo por CardChanged.
export function useBoardSummaries(boards: BoardResponse[]) {
  const [summaries, setSummaries] = useState<Record<string, BoardSummary>>({});
  const ids = useMemo(() => boards.map((board) => board.id), [boards]);

  const load = useCallback(async (id: string) => {
    try {
      const cards = await boardService.getCards(id);
      const byColumn: Record<string, number> = {};
      for (const card of cards) byColumn[card.columnId] = (byColumn[card.columnId] ?? 0) + 1;
      setSummaries((current) => ({ ...current, [id]: { total: cards.length, byColumn } }));
    } catch {
      // Sem resumo para este quadro; a tela continua funcionando.
    }
  }, []);

  useEffect(() => {
    ids.forEach((id) => void load(id));
  }, [ids, load]);

  useRealtimeEvent('CardChanged', (event) => void load(event.boardId));
  useOnReconnect(() => ids.forEach((id) => void load(id)));

  return summaries;
}
