# Noctua — Frontend

Interface web do [Noctua](../docs/00%20-%20Início.md): SPA em React 19 + TypeScript + Vite que consome a API `/api/v1` e o hub SignalR `/hubs/noctua` do backend. Arquitetura, convenções e stack em [CLAUDE.md](CLAUDE.md).

## Requisitos

- Node.js 22.12 ou superior (`.nvmrc`).
- Backend rodando em `127.0.0.1:15000` (veja o [README do backend](../noctua-backend/README.md)).

## Rodar

```bash
npm install
npm run dev
```

Serve em `http://localhost:5173` e encaminha `/api` e `/hubs` ao backend. Para apontar para outra URL, defina `NOCTUA_BACKEND_URL` em `.env` (modelo em `.env.example`; o `.env` não é versionado).

Para subir backend e frontend juntos, rode na raiz do repositório `scripts/unix/dev.sh` (Windows: `scripts\windows\dev.ps1`).

## Scripts

| Comando | Faz |
| --- | --- |
| `npm run dev` | Servidor de desenvolvimento (Vite). |
| `npm run build` | `tsc -b` e build de produção em `dist/`. |
| `npm test` | Testes (Vitest + Testing Library). |
| `npm run lint` | `oxlint src`. |
| `npm run format` | `prettier --write src`. |

## Estrutura

```
src/
├── pages/       ← uma pasta por tela, com components/ próprios
├── components/  ← common (genéricos), forms (de domínio) e layout (shell)
├── hooks/       ← estado e chamadas por funcionalidade (useFetch e useMutation são a base)
├── services/    ← um objeto por módulo da API; api/api.ts (axios) e realtime/hub.ts (SignalR)
├── contexts/    ← tema, instância, notificações e conexão em tempo real
├── routes/      ← router.tsx, PrivateRoutes (exige o token local)
├── data/        ← rótulos, ícones e constantes de domínio
├── types/       ← tipos compartilhados entre módulos
└── utils/
```

Detalhes e rotas em [`docs/07 - Estrutura de Pastas/Frontend.md`](../docs/07%20-%20Estrutura%20de%20Pastas/Frontend.md).

## Build de produção

O frontend não é publicado sozinho: `scripts/unix/build.sh` (Windows: `scripts\windows\build.ps1`) compila o `dist/` e o copia para o `wwwroot` do backend publicado, gerando um único processo.
