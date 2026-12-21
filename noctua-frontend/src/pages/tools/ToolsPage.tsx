import { useMemo, useState } from 'react';
import {
  Check,
  CircleAlert,
  Copy,
  RefreshCw,
  Search as SearchIcon,
  ShieldCheck,
} from 'lucide-react';
import {
  Button,
  Chip,
  EmptyState,
  FormError,
  Loading,
  PageHeader,
  ProgressBar,
  Stack,
  Tabs,
  useToast,
} from '../../components/common';
import { useInstalledTools } from '../../hooks/useInstalledTools';
import type { InstalledTool } from '../../services/instance/instanceService';
import { ToolIcon } from './ToolIcon';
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
} from './ToolsPage.styles';

const CATEGORY_ORDER = ['Linguagens', 'Gerenciadores de pacotes', 'Ferramentas'];

const FILTERS = [
  { id: 'all', label: 'Todas' },
  { id: 'installed', label: 'Instaladas' },
  { id: 'missing', label: 'Não instaladas' },
];

export function ToolsPage() {
  const { result, loading, error, reload } = useInstalledTools();
  const toast = useToast();
  const [filter, setFilter] = useState('all');
  const [query, setQuery] = useState('');
  const [copied, setCopied] = useState<string | null>(null);

  const tools = useMemo(() => result?.tools ?? [], [result]);
  const installedCount = tools.filter((tool) => tool.installed).length;
  const missingRequired = tools.filter((tool) => tool.required && !tool.installed);

  const visible = useMemo(() => {
    const term = query.trim().toLowerCase();
    return tools.filter((tool) => {
      if (filter === 'installed' && !tool.installed) return false;
      if (filter === 'missing' && tool.installed) return false;
      return !term || `${tool.name} ${tool.description}`.toLowerCase().includes(term);
    });
  }, [tools, filter, query]);

  async function copy(command: string) {
    try {
      await navigator.clipboard.writeText(command);
      setCopied(command);
      setTimeout(() => setCopied((current) => (current === command ? null : current)), 1800);
      toast.show(`"${command}" copiado. Cole em "Comandos liberados" da etapa.`, 'success');
    } catch {
      toast.show('Não foi possível copiar. Selecione o texto e copie manualmente.', 'error');
    }
  }

  return (
    <Stack>
      <PageHeader
        title="Ferramentas"
        subtitle="O que está instalado nesta máquina e quais comandos liberar nas automações."
        actions={
          <Button size="sm" onClick={reload} disabled={loading}>
            <RefreshCw size={14} /> Verificar de novo
          </Button>
        }
      />
      {error && <FormError message={error} />}
      {loading && !result && <Loading />}

      {result && (
        <>
          <Summary $ok={missingRequired.length === 0}>
            {missingRequired.length === 0 ? <ShieldCheck size={28} /> : <CircleAlert size={28} />}
            <SummaryText>
              <strong>
                {missingRequired.length === 0
                  ? 'Tudo o que o Noctua precisa está instalado'
                  : `Falta instalar: ${missingRequired.map((tool) => tool.name).join(', ')}`}
              </strong>
              <span>
                {missingRequired.length === 0
                  ? 'Instale outras ferramentas quando suas automações pedirem, e depois verifique de novo.'
                  : 'O Noctua precisa dessas ferramentas para funcionar. Instale e clique em “Verificar de novo”.'}
              </span>
            </SummaryText>
            <Counter>
              <span>
                {installedCount} de {tools.length} ferramentas encontradas
              </span>
              <ProgressBar
                value={installedCount}
                max={tools.length}
                label="Ferramentas encontradas"
                thin
              />
            </Counter>
          </Summary>

          <HowTo>
            <li>Veja o que você tem instalado</li>
            <li>Clique num comando para copiar</li>
            <li>Cole em “Comandos liberados” das permissões da etapa</li>
          </HowTo>

          <Toolbar>
            <Tabs items={FILTERS} active={filter} onChange={setFilter} />
            <Search>
              <SearchIcon size={14} />
              <input
                type="search"
                placeholder="Buscar ferramenta"
                aria-label="Buscar ferramenta"
                value={query}
                onChange={(event) => setQuery(event.target.value)}
              />
            </Search>
          </Toolbar>

          {visible.length === 0 && (
            <EmptyState
              title="Nenhuma ferramenta encontrada"
              description="Mude o filtro ou a busca."
            />
          )}

          {CATEGORY_ORDER.map((category) => {
            const items = visible.filter((tool) => tool.category === category);
            if (items.length === 0) return null;
            return (
              <Stack key={category} $gap={12}>
                <SectionTitle>
                  {category}
                  <small>
                    {items.filter((tool) => tool.installed).length} de {items.length} instaladas
                  </small>
                </SectionTitle>
                <Grid>
                  {items.map((tool) => (
                    <ToolItem key={tool.id} tool={tool} copied={copied} onCopy={copy} />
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

interface ToolItemProps {
  tool: InstalledTool;
  copied: string | null;
  onCopy: (command: string) => void;
}

function ToolItem({ tool, copied, onCopy }: ToolItemProps) {
  const missing = !tool.installed;
  return (
    <ToolCard $missing={missing} $alert={missing && tool.required}>
      <CardHead>
        <ToolIcon id={tool.id} muted={missing} />
        <Titles>
          <h4>{tool.name}</h4>
          <p>{tool.description}</p>
        </Titles>
        {tool.installed ? (
          <Chip tone="ok">{tool.version}</Chip>
        ) : (
          <Chip tone={tool.required ? 'err' : 'muted'}>ausente</Chip>
        )}
      </CardHead>
      {tool.installed ? (
        <Commands>
          {tool.suggestedCommands.map((command) => (
            <CommandButton
              key={command}
              type="button"
              $copied={copied === command}
              title="Copiar comando"
              onClick={() => onCopy(command)}
            >
              {command}
              {copied === command ? <Check size={12} /> : <Copy size={12} />}
            </CommandButton>
          ))}
        </Commands>
      ) : (
        <MissingNote>
          {tool.required ? 'Necessário ao Noctua. ' : ''}Não encontrada no PATH desta máquina.
        </MissingNote>
      )}
    </ToolCard>
  );
}
