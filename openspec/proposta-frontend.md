# Proposta — Frontend do Noctua

Levantamento do que o `kerdos-frontend` faz, do que já está decidido nos docs do Noctua e do que precisa ser adaptado, com a divisão em mudanças OpenSpec (mesmo formato do backend, ver `ordem-de-execucao.md`).

## 1. Contexto

- O backend está praticamente completo (mudanças 1–14 marcadas; 15 em commit). Existem controllers `V1` de Automation, Run, Task, Board, Todo, Notification, ModelProfile, Workspace, Secret, Dashboard, Settings, Instance e Portability, além do hub `/hubs/noctua`.
- `noctua-frontend/` **não existe ainda**. Já existem o protótipo (`prototipo/index.html`), `docs/07 - Estrutura de Pastas/Frontend.md` e `docs/06 - Arquitetura/Frontend - Arquitetura.md`, que dizem "mesmo esqueleto do Kerdos".
- Objetivo: criar `noctua-frontend/` replicando a arquitetura do Kerdos e tratando só o que o Noctua tem de diferente (token local, tempo real, grafo, Kanban, servido pelo backend).

## 2. O que o Kerdos faz (e vamos manter)

| Tema | Padrão do Kerdos |
| --- | --- |
| Stack | React 19, TS, Vite, styled-components v6, react-router-dom v7, axios, lucide-react, oxlint, prettier, vitest + Testing Library (jsdom) |
| Camadas | `Page → Hook → Service → api.ts`. Pages não chamam services; components são presentacionais; services são objetos literais sem estado |
| Componente | Pasta própria: `Button/Button.tsx` + `Button.styles.ts`; props de estilo com `$` (transient props); barrel `components/common/index.ts` |
| Co-locação | Componente de uma página só fica em `pages/<feature>/components/<Nome>/`; usado em 2+ páginas sobe para `components/common` |
| Hooks | Um por operação. Leitura: `{ data, loading, error, reload }` com `useCallback` + `useEffect`. Mutação: `{ execute, loading, error }`. `extractApiError` em todo `catch` |
| Nomes | `*Response` / `*Payload` para tipos de API; `<x>Service`; `use<Feature>`; `<Componente>.styles.ts` |
| Tema | Variáveis CSS em `globalStyle.ts` (`:root` e `[data-theme="dark"]`), `ThemeContext` persiste em `localStorage` |
| Rotas | `routes/router.tsx` (`createBrowserRouter`), `PrivateRoutes` (guarda) e `PublicRoutes`; `ErrorBoundary` e `RouteErrorFallback` |
| Estado global | Só contexts pequenos (`Theme`, `Period`, `CoupleLink`); formulários com estado local |
| Dados estáticos | `data/` (rótulos, ícones, cores por enum, `navItems`, `domains`) |
| Testes | `*.test.ts(x)` ao lado do código, `src/test/setup.ts`; foco em hooks e utils |
| TS | `verbatimModuleSyntax`, `erasableSyntaxOnly`, `noUnused*`; evitar `any` |

## 3. Onde o Noctua difere (decisões a registrar)

1. **Auth**: sem login nem refresh. Token estático `nct_…` em `localStorage` (`noctua:token`). `PrivateRoutes` sem token → `/setup`; qualquer 401 limpa o token e volta a `/setup`. Sem `restoreSession`, sem cookies (`withCredentials` desligado).
2. **Origem única (ADR-04)**: o build vai para `wwwroot` do backend. `domains.ts` usa URL relativa (`/api/v1`, `/hubs/noctua`), sem `VITE_API_URL`. Em dev, proxy do Vite para `http://127.0.0.1:15000` (`/api` e `/hubs`, com `ws: true`). Sem PWA, Dockerfile e nginx do Kerdos.
3. **Tempo real (ADR-07)**: novo `services/realtime/hub.ts` (SignalR com token em `access_token`, reconexão automática) e `RealtimeContext` com `subscribe(evento, handler)`. Hooks ao vivo (`useRuns`, `useRunLiveLog`, `useBoard`, `useNotifications`) fazem fetch inicial + assinatura e **recarregam ao reconectar**. O hub só envia; ações sempre por REST.
4. **Bibliotecas novas**: `@microsoft/signalr`, `@xyflow/react` (editor de fluxo), `@dnd-kit` (Kanban e TODO). Sem `recharts` (o painel do protótipo não tem gráficos).
5. **Tema**: escuro por padrão (no Kerdos é claro). Tokens extraídos do `prototipo/index.html` para `globalStyle.ts`.
6. **Mensagens**: PT-BR; datas relativas em `utils/formatters.ts`, fuso vindo da instância.
7. **Erros**: o backend devolve `ErrorOr` mapeado em problem details; `extractApiError` precisa ler `title/detail/errors` além de `message/description`. A confirmar contra `Presentation/Filters`.

## 4. Pontos em aberto (recomendação em negrito)

- **Hooks em pasta única?** O Kerdos chega a ~70 arquivos soltos em `hooks/`. Para o Noctua (~35) **manter plano, como no Kerdos e no doc**; reavaliar se passar de ~50.
- **Onde ficam os tipos?** O Kerdos declara `*Response/*Payload` dentro do service; o doc do Noctua prevê `types/`. **Tipos no service do módulo, e `types/` só para o que é compartilhado** (grafo da automação, estados de execução, notificações), porque o contrato do grafo é grande e usado por editor, execução e importação.
- **Cache/dados do servidor**: o Kerdos não usa React Query. **Manter hooks próprios**, por consistência; a lista de execuções ao vivo é o único caso que pede cuidado (item 3).
- **Estrutura de componentes no doc**: `docs/07/Frontend.md` lista componentes como arquivos soltos; **seguir o Kerdos (uma pasta por componente com `.styles.ts`) e corrigir o doc**. Também adicionar `routes/router.tsx`, que o doc omite.
- **Contrato da API**: não há OpenAPI consumido. **Escrever os tipos à mão a partir dos DTOs** e conferir com o Swagger do backend em cada mudança; gerar tipos fica fora de escopo.

## 5. Divisão em mudanças

Segue o formato do backend (uma mudança = um marco usável, com `proposal/design/specs/tasks`). Pré-requisito comum: backend 2 em diante.

| # | Mudança | Entrega | Backend necessário |
| --- | --- | --- | --- |
| F1 | `setup-frontend-foundation` | Projeto Vite, tooling, proxy e build para `wwwroot`, `globalStyle`/tema, `api.ts`, `apiError`, `router`, guardas, tela `/setup`, `AppLayout` (Sidebar, Header), `components/common` (Button, Input, Select, Toggle, Chip, Modal, Toast, Loading, FormError, EmptyState, Tabs, ErrorBoundary), `lint`/`test`/`build` | 2 |
| F2 | `add-frontend-realtime-and-instance` | `hub.ts`, `RealtimeContext`, `InstanceContext`, rodapé da sidebar (status do Claude e fila), indicador de conexão | 2, 4, 9 |
| F3 | `add-frontend-settings` | Configurações (acesso ao Claude, espaços de trabalho, cofre, limites, instância/rotação de token) e Perfis de modelo | 3, 5 |
| F4 | `add-frontend-automations` | Lista (ativar/pausar/arquivar/duplicar, modelos, importar/exportar), editor com abas Gatilhos, Destino, Versões (diff e restauração), pendências | 7, 8, 12 |
| F5 | `add-frontend-flow-editor` | Aba Fluxo com `@xyflow/react`: etapas, ligações, painel da etapa, permissões, condições, repetição, atrasos, aprovação | 7, 11 |
| F6 | `add-frontend-runs` | Execuções: lista com filtros, detalhe, linha do tempo, log ao vivo, aprovar/rejeitar, cancelar, reexecutar, executar agora/teste | 9, 10, 11 |
| F7 | `add-frontend-boards-and-todos` | Quadros (colunas, cartões, arrastar e soltar), TODO lists, ações a partir da tarefa | 6, 13 |
| F8 | `add-frontend-notifications-and-dashboard` | Sino, `NotificationsContext`, central com filtros e ações, avisos na tela, preferências/silêncio, Painel inicial | 14, 15 |

Ordem sugerida: F1 → F2 → F3 → F4 → F5 → F6 → F7 → F8. Paralelizáveis após F2: F3, F6 (só leitura) e F7. F5 depende de F4.

Marcos: **F1** shell navegável e autenticada; **F4** cadastro completo de automações; **F6** "executar agora" visível de ponta a ponta; **F8** paridade com o protótipo.

## 6. Convenções que as mudanças vão cumprir

- Cada mudança cita os `RN-*` implementados em commits e PRs.
- Teste para todo hook com lógica (incluindo reconexão do hub, com `hub` falso) e para `utils`; nunca chamar backend real.
- `npm run lint`, `npm run test` e `npm run build` verdes antes de marcar a mudança.
- `README`/`CLAUDE.md` do `noctua-frontend` espelhando o do Kerdos, com as diferenças da seção 3.
- Scripts em `scripts/` passam a construir o frontend antes de publicar o backend.

## 7. Riscos

| Risco | Mitigação |
| --- | --- |
| Editor de fluxo é a parte mais complexa e pode virar página gigante (o `AccountsPage` do Kerdos importa ~50 estilos) | F5 separada; `FlowCanvas`, `StepNode`, `LinkEdge`, `StepPanel` em pastas com estilos próprios; estado do grafo em hook dedicado |
| Log ao vivo grande trava a tela | Janela/virtualização e limite de linhas no `useRunLiveLog` |
| Perda de eventos em queda do hub | Recarregar o estado por REST ao reconectar |
| Divergência de contrato com o backend | Tipos conferidos com o Swagger a cada mudança |
| Token em `localStorage` | Aceito pelo modelo de ameaça local (RN-P09); nenhum outro dado sensível guardado |
