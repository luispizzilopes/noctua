import { useMemo, useState } from 'react';
import {
  Check,
  CircleAlert,
  Copy,
  Globe,
  Plug,
  RefreshCw,
  Search as SearchIcon,
  ShieldCheck,
  Terminal,
} from 'lucide-react';
import {
  Button,
  Chip,
  EmptyState,
  FormError,
  Loading,
  Muted,
  PageHeader,
  ProgressBar,
  Stack,
  Tabs,
  useToast,
} from '../../components/common';
import { useMcpServers } from '../../hooks/useMcpServers';
import type { McpServer } from '../../services/instance/instanceService';
import { BrandTile } from '../tools/ToolIcon';
import {
  CardHead,
  CommandButton,
  Commands,
  Counter,
  Grid,
  HowTo,
  MissingNote,
  Search,
  SectionTitle,
  Summary,
  SummaryText,
  Titles,
  ToolCard,
  Toolbar,
} from '../tools/ToolsPage.styles';
import { getMcpBrand } from './mcpIcons';
import { LoadingBox } from './McpPage.styles';

const FILTERS = [
  { id: 'all', label: 'Todas' },
  { id: 'connected', label: 'Conectadas' },
  { id: 'attention', label: 'Precisam de atenção' },
];

const GROUPS = [
  { connector: false, title: 'Configuradas nesta máquina' },
  { connector: true, title: 'Conectores da conta Claude' },
];

export function McpPage() {
  const { result, loading, error, reload } = useMcpServers();
  const toast = useToast();
  const [filter, setFilter] = useState('all');
  const [query, setQuery] = useState('');
  const [copied, setCopied] = useState<string | null>(null);

  const servers = useMemo(() => result?.servers ?? [], [result]);
  const connectedCount = servers.filter((server) => server.state === 'connected').length;
  const attention = servers.filter((server) => server.state !== 'connected');

  const visible = useMemo(() => {
    const term = query.trim().toLowerCase();
    return servers.filter((server) => {
      if (filter === 'connected' && server.state !== 'connected') return false;
      if (filter === 'attention' && server.state === 'connected') return false;
      return !term || `${server.name} ${server.origin}`.toLowerCase().includes(term);
    });
  }, [servers, filter, query]);

  async function copy(name: string) {
    try {
      await navigator.clipboard.writeText(name);
      setCopied(name);
      setTimeout(() => setCopied((current) => (current === name ? null : current)), 1800);
      toast.show(`"${name}" copiado. Cole em "Integrações (MCP) liberadas" da etapa.`, 'success');
    } catch {
      toast.show('Não foi possível copiar. Selecione o texto e copie manualmente.', 'error');
    }
  }

  return (
    <Stack>
      <PageHeader
        title="Integrações (MCP)"
        subtitle="As integrações que o seu Claude Code tem e o nome para liberar em cada etapa."
        actions={
          <Button size="sm" onClick={reload} disabled={loading}>
            <RefreshCw size={14} /> Verificar de novo
          </Button>
        }
      />
      {error && <FormError message={error} />}
      {loading && !result && (
        <LoadingBox>
          <Loading />
          <Muted>Verificando a conexão de cada integração. Pode levar alguns segundos.</Muted>
        </LoadingBox>
      )}

      {result && servers.length === 0 && (
        <EmptyState
          title="Nenhuma integração configurada"
          description="Adicione integrações no Claude Code (comando `claude mcp add`) e volte aqui para liberá-las nas automações."
        />
      )}

      {servers.length > 0 && (
        <>
          <Summary $ok={attention.length === 0}>
            {attention.length === 0 ? <ShieldCheck size={28} /> : <CircleAlert size={28} />}
            <SummaryText>
              <strong>
                {attention.length === 0
                  ? 'Todas as integrações estão conectadas'
                  : `${attention.length} ${attention.length === 1 ? 'integração precisa' : 'integrações precisam'} de atenção`}
              </strong>
              <span>
                {attention.length === 0
                  ? 'Libere só as que cada etapa precisa: o padrão é nenhuma.'
                  : 'Para autenticar ou corrigir, abra o Claude Code num terminal e use o comando /mcp.'}
              </span>
            </SummaryText>
            <Counter>
              <span>
                {connectedCount} de {servers.length} conectadas
              </span>
              <ProgressBar
                value={connectedCount}
                max={servers.length}
                label="Integrações conectadas"
                thin
              />
            </Counter>
          </Summary>

          <HowTo>
            <li>Escolha a integração que a etapa vai usar</li>
            <li>Clique no nome para copiar</li>
            <li>Cole em “Integrações (MCP) liberadas” das permissões da etapa</li>
          </HowTo>

          <Toolbar>
            <Tabs items={FILTERS} active={filter} onChange={setFilter} />
            <Search>
              <SearchIcon size={14} />
              <input
                type="search"
                placeholder="Buscar integração"
                aria-label="Buscar integração"
                value={query}
                onChange={(event) => setQuery(event.target.value)}
              />
            </Search>
          </Toolbar>

          {visible.length === 0 && (
            <EmptyState
              title="Nenhuma integração encontrada"
              description="Mude o filtro ou a busca."
            />
          )}

          {GROUPS.map(({ connector, title }) => {
            const items = visible.filter((server) => server.connector === connector);
            if (items.length === 0) return null;
            return (
              <Stack key={title} $gap={12}>
                <SectionTitle>
                  {title}
                  <small>
                    {items.filter((server) => server.state === 'connected').length} de{' '}
                    {items.length} conectadas
                  </small>
                </SectionTitle>
                <Grid>
                  {items.map((server) => (
                    <McpItem key={server.name} server={server} copied={copied} onCopy={copy} />
                  ))}
                </Grid>
              </Stack>
            );
          })}
        </>
      )}
    </Stack>
  );
}

interface McpItemProps {
  server: McpServer;
  copied: string | null;
  onCopy: (name: string) => void;
}

function McpItem({ server, copied, onCopy }: McpItemProps) {
  const connected = server.state === 'connected';
  const Kind = server.kind === 'remote' ? Globe : Terminal;
  return (
    <ToolCard $missing={!connected} $alert={server.state === 'failed'}>
      <CardHead>
        <BrandTile
          brand={getMcpBrand(server.name, server.connector)}
          fallback={Plug}
          muted={!connected}
        />
        <Titles>
          <h4>{server.name}</h4>
          <p>
            <Kind size={11} style={{ verticalAlign: '-1px' }} />{' '}
            {server.kind === 'remote' ? 'Servidor' : 'Programa local'} · {server.origin}
          </p>
        </Titles>
        {connected && <Chip tone="ok">conectada</Chip>}
        {server.state === 'needsAuthentication' && <Chip tone="warn">autenticar</Chip>}
        {server.state === 'failed' && <Chip tone="err">falhou</Chip>}
      </CardHead>
      {connected ? (
        <Commands>
          <CommandButton
            type="button"
            $copied={copied === server.permissionName}
            title="Copiar nome para liberar"
            onClick={() => onCopy(server.permissionName)}
          >
            {server.permissionName}
            {copied === server.permissionName ? <Check size={12} /> : <Copy size={12} />}
          </CommandButton>
        </Commands>
      ) : (
        <MissingNote>
          {server.state === 'needsAuthentication'
            ? 'Precisa de login. Abra o Claude Code e use /mcp para autenticar.'
            : 'Não conectou. Confira a configuração com /mcp no Claude Code.'}
        </MissingNote>
      )}
    </ToolCard>
  );
}
