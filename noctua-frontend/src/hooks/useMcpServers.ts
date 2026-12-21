import { instanceService } from '../services/instance/instanceService';
import { useFetch } from './useFetch';

// As integrações (MCP) do Claude Code da máquina; `reload` verifica as conexões de novo.
export function useMcpServers() {
  const { data, loading, error, reload } = useFetch(() => instanceService.getMcpServers(), []);
  return { result: data, loading, error, reload };
}
