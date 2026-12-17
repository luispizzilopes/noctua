import { useFetch } from './useFetch';
import { todoService } from '../services/todo/todoService';

export function useTodoLists() {
  const { data, loading, error, reload, refresh } = useFetch(() => todoService.getAll(), []);
  return { lists: data?.items ?? [], loading, error, reload, refresh };
}
