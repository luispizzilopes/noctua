import { useFetch } from './useFetch';
import { boardService } from '../services/board/boardService';

export function useBoards() {
  const { data, loading, error, reload, refresh } = useFetch(() => boardService.getAll(), []);
  return { boards: data?.items ?? [], loading, error, reload, refresh };
}
