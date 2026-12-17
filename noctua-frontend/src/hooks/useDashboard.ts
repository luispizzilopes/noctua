import { useOnReconnect, useRealtimeEvent } from '../contexts/RealtimeContext';
import { dashboardService } from '../services/dashboard/dashboardService';
import { useFetch } from './useFetch';

// Painel inicial; recarrega quando uma execução muda de estado ou a conexão volta (RN-G02).
export function useDashboard() {
  const { data, loading, error, reload, refresh } = useFetch(() => dashboardService.get(), []);
  useRealtimeEvent('RunStateChanged', refresh);
  useOnReconnect(refresh);
  return { dashboard: data, loading, error, reload };
}

export function useUsage(days: number) {
  const { data, loading, error } = useFetch(() => dashboardService.getUsage(days), [days]);
  return { usage: data, loading, error };
}
