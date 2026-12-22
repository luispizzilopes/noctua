## Why

O backend do Noctua já expõe automações, execuções, quadros, TODO lists, notificações, perfis de modelo, espaços de trabalho, cofre, configurações e painel pela API `/api/v1` e pelo hub `/hubs/noctua`, mas não existe interface: tudo depende de chamadas manuais. O frontend entrega ao usuário cada funcionalidade do backend, seguindo o protótipo visual e a arquitetura do `kerdos-frontend`. Ver o levantamento em `openspec/proposta-frontend.md`.

## What Changes

- Novo projeto `noctua-frontend/` (React 19, TypeScript, Vite, styled-components, react-router-dom, axios, `@microsoft/signalr`, `@xyflow/react`, `@dnd-kit`, lucide-react, oxlint, prettier, vitest), com a arquitetura do Kerdos: `Page → Hook → Service → api.ts`, componente + `.styles.ts` em pasta própria, `extractApiError` em todo `catch`.
- Build servido pelo backend em `wwwroot` (processo único, ADR-04); em desenvolvimento, proxy do Vite para `127.0.0.1:15000`.
- Primeiro acesso em `/setup` e acesso por token local (`noctua:token`), com retorno a `/setup` em caso de 401 (RN-P09).
- Tema escuro por padrão com alternância, layout com sidebar (status do Claude e da fila), cabeçalho e sino de notificações.
- Conexão única ao hub SignalR com reconexão e recarga do estado ao reconectar; telas ao vivo para execuções, log, quadros, listas, notificações e fila.
- Telas: Painel, Automações (lista, importar/exportar, modelos), Editor (Fluxo, Gatilhos, Destino e notificações, Versões), Execuções (detalhe, linha do tempo, log ao vivo, aprovação), Quadros, TODO lists, Notificações, Perfis de modelo e Configurações (acesso ao Claude, espaços de trabalho, cofre, limites, instância).
- Correção de `docs/07 - Estrutura de Pastas/Frontend.md` (componentes em pastas, `routes/router.tsx`) e `README`/`CLAUDE.md` do frontend; `scripts/` passam a construir o frontend antes de publicar o backend.

## Capabilities

### New Capabilities
- `frontend-shell`: projeto, tooling, build em `wwwroot`, acesso por token local, tema, rotas, layout e componentes comuns.
- `frontend-realtime`: conexão com o hub, assinatura de eventos, reconexão e status da instância (Claude e fila).
- `frontend-settings`: configurações, espaços de trabalho, cofre, limites, rotação de token e perfis de modelo.
- `frontend-automations`: lista, ciclo de vida, modelos, importar/exportar, gatilhos, destino, notificações da automação, versões e pendências.
- `frontend-flow-editor`: editor visual do fluxo em cascata e painel da etapa.
- `frontend-runs`: execuções, detalhe, log ao vivo, aprovações, cancelamento, reexecução e execução de teste.
- `frontend-boards-and-todos`: quadros, colunas, cartões, TODO lists, arrastar e soltar e ações a partir da tarefa.
- `frontend-notifications-and-dashboard`: central de notificações, sino, avisos na tela, silêncio e painel inicial com consumo.

### Modified Capabilities
(nenhuma)

## Impact

- Novo diretório `noctua-frontend/`; nenhuma mudança de contrato no backend.
- Backend: nenhuma alteração; o `Presentation` já serve `wwwroot` (`UseStaticFiles`) com fallback para `index.html`.
- `scripts/` (dev, build e instalação como serviço) e `docs/` atualizados.
- Depende das mudanças de backend 1–15 (ordem em `openspec/ordem-de-execucao.md`).
