## Context

O backend expõe a API `/api/v1` e o hub `/hubs/noctua` e já serve `wwwroot` com fallback para `index.html`. Não há frontend. A arquitetura segue o `kerdos-frontend` (levantamento em `openspec/proposta-frontend.md`; docs em `docs/06 - Arquitetura/Frontend - Arquitetura.md` e `docs/07 - Estrutura de Pastas/Frontend.md`). O visual segue `prototipo/index.html`.

## Goals / Non-Goals

**Goals:** cobrir na interface todas as funcionalidades do backend; mesmo esqueleto, nomes e regras de dependência do Kerdos; tempo real confiável.

**Non-Goals:** mudar contratos do backend; gerar tipos a partir de OpenAPI; PWA, i18n, mobile; autenticação por usuário; React Query ou store global.

## Decisions

- **Camadas do Kerdos**: `Page → Hook → Service → api.ts`. Pages não chamam services; services são objetos literais sem estado; hooks de leitura devolvem `{ data, loading, error, reload }` e os de mutação `{ execute, loading, error }`; `extractApiError` em todo `catch`.
- **Componentes**: uma pasta por componente com `X.tsx` e `X.styles.ts` (props de estilo com `$`); reutilizados em 2+ páginas vão para `components/common` com barrel; os demais ficam em `pages/<feature>/components/<X>/`. Contraria a lista de arquivos soltos de `docs/07/Frontend.md`, que será corrigida.
- **Hooks planos** em `hooks/`, um por operação, como no Kerdos; reavaliar agrupar por feature se passar de ~50.
- **Tipos** `*Response`/`*Payload` no service do módulo; `types/` só para o compartilhado (grafo da automação, estados de execução, notificações).
- **Auth local**: `api.ts` com axios sem cookies, interceptor de `Authorization: Bearer` lendo `noctua:token`; resposta 401 remove o token e navega a `/setup` (sem refresh). `PrivateRoutes` redireciona sem token; `PublicRoutes` leva `/setup` ao Painel se já houver token válido.
- **Rotas** em `routes/router.tsx` (`createBrowserRouter`), com `AppRoutes` só renderizando o `RouterProvider`, e páginas por rota carregadas com `lazy` (o editor de fluxo e o Kanban são pesados).
- **Origem única**: `data/domains.ts` com caminhos relativos; `vite.config.ts` com proxy de `/api` e `/hubs` (`ws: true`) para `127.0.0.1:15000` e `build.outDir` para o `wwwroot` do backend via script (não fixo no `vite.config`).
- **Tempo real**: `services/realtime/hub.ts` cria a conexão (`withAutomaticReconnect`, token em `accessTokenFactory`). `RealtimeContext` expõe `status` e `subscribe(evento, handler) → unsubscribe`, com contagem de assinantes por evento. Hooks ao vivo fazem busca inicial, assinam e **recarregam ao reconectar** (evita perder eventos). O hub é só de saída; toda ação é REST.
- **Log ao vivo**: `useRunLiveLog` carrega o log existente e acrescenta `RunLogAppended` com buffer limitado (ex.: 2.000 linhas) e "carregar anteriores"; rolagem automática pausa quando o usuário rola para cima.
- **Editor de fluxo**: `@xyflow/react` com nós e ligações próprios (`StepNode`, `LinkEdge`); o estado do grafo vive em hook (`useFlowGraph`) com histórico para desfazer; conversão grafo ⇄ DTO da API em função pura testada. Validação final é sempre do backend.
- **Kanban/TODO**: `@dnd-kit` com atualização otimista e reversão em erro; posição enviada como a API definir (posição fracionária no backend), sem renumerar no cliente.
- **Contexts**: `ThemeContext`, `RealtimeContext`, `NotificationsContext` (contador, recentes e avisos) e `InstanceContext` (Claude, fila, fuso). Formulários com estado local.
- **Tema**: tokens em `globalStyle.ts` (`:root` claro e `[data-theme="dark"]`), escuro por padrão, extraídos do protótipo; chave `noctua:theme`.
- **Datas e formatos**: `utils/formatters.ts` (relativas, duração, tokens) usando o fuso da instância; backend entrega UTC.
- **Testes**: vitest + Testing Library; hooks com service falso, `hub` falso para os de tempo real, `utils` e conversão do grafo. Sem backend real. Teste manual no navegador por tela, contra o backend com o CLI falso.
- **Qualidade**: `oxlint`, `prettier`, `tsc -b` no build; `any` proibido.

## Risks / Trade-offs

- [Editor de fluxo grande] → tarefas próprias, componentes pequenos em pastas, estado em hook.
- [Contrato escrito à mão diverge da API] → conferir com o Swagger por módulo; testes de conversão.
- [Eventos perdidos em queda do hub] → recarga por REST ao reconectar.
- [Log gigante] → buffer limitado e carga sob demanda.
- [Hooks planos crescem] → critério de reavaliação (~50).
- [Token em `localStorage`] → aceito pelo modelo local (RN-P09); nenhum outro dado sensível guardado.

## Migration Plan

Sem migração de dados. Publicação: `scripts/` constroem o frontend, copiam `dist` para `wwwroot` do backend e publicam um único processo; reversão removendo o conteúdo de `wwwroot`.

## Open Questions

- Formato exato do problem details dos erros (`title`/`detail`/`errors`) a confirmar em `Presentation/Filters` ao implementar `extractApiError`.
- Biblioteca de ícones por tipo de etapa e paleta de estados, definidas junto ao protótipo na fase de tema.
