import { instanceService } from '../services/instance/instanceService';
import { useFetch } from './useFetch';

// O que a máquina tem instalado (linguagens, pacotes, ferramentas); `reload` verifica de novo.
export function useInstalledTools() {
  const { data, loading, error, reload } = useFetch(() => instanceService.getInstalledTools(), []);
  return { result: data, loading, error, reload };
}
