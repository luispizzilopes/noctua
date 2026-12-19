# Noctua — Frontend

SPA em React/TypeScript do orquestrador local de automações com o Claude Code. Consome a API `/api/v1` e o hub SignalR `/hubs/noctua` do `noctua-backend`. Segue a arquitetura do `kerdos-frontend`. Especificação em `openspec/changes/add-frontend/`; levantamento em `openspec/proposta-frontend.md`.

## Stack

React 19, TypeScript 6, Vite, styled-components v6, react-router-dom v7, axios, `@microsoft/signalr`, `@xyflow/react` (editor de fluxo), `@dnd-kit` (Kanban/TODO), lucide-react, oxlint, prettier, vitest + Testing Library.

## Comandos

```bash
npm install
npm run dev      # http://localhost:5173, proxy de /api e /hubs para 127.0.0.1:15000
npm run build    # tsc -b && vite build
npm run lint     # oxlint src
npm test         # vitest run
npm run format   # prettier --write src
```

`NOCTUA_BACKEND_URL` (em `.env`, modelo em `.env.example`) define o alvo do proxy; o `.env` não é versionado. O proxy reescreve o `Host` porque o backend só aceita `127.0.0.1`/`localhost` na porta da instância (RN-P09).

Pacote final (um único processo, ADR-04): `scripts/unix/build.sh` (Windows: `scripts\windows\build.ps1`) publica o backend e copia `dist` para `wwwroot`.

## Arquitetura

```
Page / Component → Hook (use<Feature>) → Service (<domain>Service) → api.ts (axios) | realtime/hub.ts (SignalR)
```

- **Pages** orquestram e chamam hooks; não chamam services.
- **Hooks** guardam estado. Leitura: `{ data, loading, error, reload }`; mutação: `{ execute, loading, error }`. `extractApiError` em todo `catch`.
- **Services** são objetos literais sem estado. Tipos `*Response`/`*Payload` ficam no service do módulo; `types/` só para o que é compartilhado.
- **Components** são presentacionais, cada um em pasta própria: `X.tsx` + `X.styles.ts` (props de estilo com `$`). Usado em uma página só: `pages/<feature>/components/<X>/`; em duas ou mais: `components/common` (barrel `index.ts`).
- Rotas em `routes/router.tsx` (`createBrowserRouter`); `AppRoutes.tsx` só renderiza o `RouterProvider`. A lista de rotas está em `docs/07 - Estrutura de Pastas/Frontend.md`.

## Acesso

Sem login. Token local `nct_…` em `localStorage` (`noctua:token`), enviado em `Authorization: Bearer`. Sem token, ou 401 da API (o interceptor limpa o token e dispara `noctua:unauthorized`), `PrivateRoutes` leva a `/setup`. Nunca guardar outro dado sensível.

## Diferenças em relação ao Kerdos

Tema escuro por padrão (`noctua:theme`); origem única (URLs relativas, sem `VITE_API_URL`); sem PWA/Docker/nginx; tempo real via SignalR; sem refresh de sessão.

## Testes

Vitest com serviços e `hub` falsos; nunca o backend real.
