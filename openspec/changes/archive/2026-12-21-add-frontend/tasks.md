## 1. Fundação

- [x] 1.1 Criar `noctua-frontend/` (Vite, React 19, TS, styled-components, react-router-dom, axios, lucide-react, oxlint, prettier, vitest) com `tsconfig`, `.nvmrc`, `README` e `CLAUDE.md` espelhando o Kerdos; verificar `npm run lint`, `test` e `build` verdes
- [x] 1.2 `data/domains.ts` relativo e proxy do Vite para `/api` e `/hubs`; verificar `npm run dev` falando com o backend local
- [x] 1.3 `globalStyle.ts` com tokens do protótipo (escuro padrão) e `ThemeContext`; verificar persistência do tema
- [x] 1.4 `services/api/api.ts` (token `noctua:token`, 401 → limpa e vai a `/setup`) e `utils/apiError.ts`; verificar com testes
- [x] 1.5 `routes/router.tsx`, `PrivateRoutes`, `PublicRoutes`, `ErrorBoundary`, página de não encontrado; verificar redirecionamento sem token e F5 em rota interna
- [x] 1.6 `components/common` (Button, Input, Select, Toggle, Chip, StatusChip, Modal, Toast, Loading, FormError, EmptyState, Tabs, Logo) com barrel e `.styles.ts`
- [ ] 1.7 `components/layout` (AppLayout, Sidebar, Header) e `data/navItems.ts`; verificar navegação e layout em tela pequena
- [x] 1.8 `SetupPage` com `instanceService` (status público, setup, token); verificar primeiro acesso com instância nova e token inválido
- [x] 1.9 Scripts de build copiando `dist` para `wwwroot` do backend; verificar `http://127.0.0.1:15000` servindo a interface

## 2. Tempo real e instância

- [x] 2.1 `services/realtime/hub.ts` e `RealtimeContext` (`status`, `subscribe`); verificar com testes e `hub` falso
- [x] 2.2 Recarga ao reconectar e indicador "Reconectando…"; verificar derrubando o backend
- [x] 2.3 `InstanceContext` e rodapé da sidebar (Claude e fila, `QueueStatusChanged`); verificar com instância sem Claude autenticado

## 3. Configurações e perfis de modelo

- [x] 3.1 `settingsService`, `useSettings`, cartões Limites e Instância (rotação de token com aviso); verificar que o novo token é guardado e o antigo cai
- [x] 3.2 `ClaudeAccessCard` com status e teste de modelo; verificar que nenhuma credencial é pedida
- [x] 3.3 `workspaceService`, hooks e `WorkspacesCard` (pastas sensíveis); verificar recusa de exclusão em uso
- [x] 3.4 `secretService`, hooks e `SecretsCard` sem exibir valores; verificar substituição e exclusão
- [x] 3.5 `modelProfileService`, hooks e `ModelProfilesPage` (padrão, reserva, modelos sugeridos, consumo); verificar um único padrão

## 4. Automações

- [x] 4.1 `automationService`, tipos e hooks (`useAutomations`, `useAutomation`, `useSaveAutomation`, `useAutomationActions`); verificar com testes
- [x] 4.2 `AutomationsPage` (filtros, estados, ativar/pausar/retomar/duplicar/arquivar/excluir com confirmação); verificar erros de ativação exibidos
- [x] 4.3 `TemplatePickerModal` e criação do zero/por modelo/duplicando
- [x] 4.4 `AutomationEditorPage` com dados gerais, variáveis, etiquetas e aviso de alterações não salvas; verificar erros por campo
- [x] 4.5 Aba Gatilhos com vigência, perdidas, sobreposição, prioridade e `useNextOccurrences`; verificar próximas 5
- [x] 4.6 Aba Destino e notificações (destino, modo, coluna por estado, preferências, silenciar); verificar alta não desligável
- [x] 4.7 Aba Versões com diff e restauração; verificar nova versão após restaurar
- [x] 4.8 Exportar e `ImportModal` (resumo, conflito de nome, formato mais novo, pendências); verificar com arquivo exportado pelo backend

## 5. Editor de fluxo

- [x] 5.1 Conversão grafo ⇄ DTO em função pura e `useFlowGraph` com desfazer; verificar com testes
- [x] 5.2 `FlowCanvas`, `StepNode`, `LinkEdge` (adicionar, mover, remover, ligar); verificar recusa de ciclo
- [x] 5.3 `StepPanel` (instrução com variáveis, modelo, permissões, retorno, tempo e tentativas)
- [x] 5.4 Condições, ramificação, repetição por item, atraso e estado final nos nós e ligações
- [x] 5.5 Etapa de aprovação com prazo e saídas; verificar exibição no nó
- [x] 5.6 Erros de validação da API destacados no grafo; verificar salvar e reabrir preservando posições

## 6. Execuções

- [x] 6.1 `runService`, tipos, `data/runStates.ts` e hooks (`useRuns`, `useRun`, `useRunActions`); verificar com testes
- [x] 6.2 `RunsPage` com filtros e atualização por `RunStateChanged`; verificar mudança de estado ao vivo
- [x] 6.3 `RunDetail` e `StepTimeline` (retorno por etapa, artefatos, resultado final)
- [x] 6.4 `useRunLiveLog` e `LiveLog` (buffer limitado, rolagem pausável, carregar anteriores); verificar com `hub` falso e log grande
- [x] 6.5 Ações: executar agora, teste, cancelar, reexecutar (início ou etapa), aprovar e `RejectModal`; verificar habilitação por estado
- [x] 6.6 Fila exibida na página; verificar com duas execuções

## 7. Quadros e TODO

- [x] 7.1 `boardService`, hooks e `BoardsPage` com colunas (criar, renomear, reordenar, remover); verificar recusa em destino ativo
- [x] 7.2 Cartões com `@dnd-kit`, atualização otimista e reversão; verificar `CardChanged` vindo de outra aba
- [x] 7.3 `TaskCard` com artefatos e ações (abrir execução, reexecutar, aprovar, rejeitar, disparar outra automação)
- [x] 7.4 `todoService`, hooks e `TodosPage` (listas, itens, concluir, reordenar); verificar `TodoItemChanged`

## 8. Notificações e Painel

- [x] 8.1 `notificationService`, `NotificationsContext` e `NotificationBell`; verificar contador por `NotificationCreated` e `NotificationsRead`
- [x] 8.2 Avisos na tela para alta/média com alerta, respeitando silêncio; verificar sem aviso durante o silêncio
- [x] 8.3 `NotificationsPage` com filtros, agrupadas, marcar lidas e ações; verificar resolvida após aprovar pelo cartão
- [ ] 8.4 `dashboardService`, `useDashboard` e `DashboardPage` (24 h, execução em andamento, aprovações, próximas, recentes, consumo e orçamento); verificar ao vivo

## 9. Fechamento

- [ ] 9.1 Revisão contra `prototipo/index.html` tela a tela e em tela pequena
- [x] 9.2 Corrigir `docs/07 - Estrutura de Pastas/Frontend.md` e `Frontend - Arquitetura.md`; atualizar `CLAUDE.md` do monorepo e `scripts/`
- [ ] 9.3 `npm run lint`, `test` e `build` verdes; fluxo ponta a ponta manual (criar automação → executar → aprovar → ver tarefa e notificação)
