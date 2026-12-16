---
tipo: estrutura
tags: [noctua, estrutura]
---
# Monorepo

Diferente do Kerdos (um repositório git por projeto), o Noctua é **um único repositório** com backend, frontend e documentação. Os nomes das pastas seguem o padrão `kerdos-backend` / `kerdos-frontend`.

```
noctua/
├── noctua-backend/            ← solução .NET (Clean Architecture) — ver [[Backend]]
│   ├── ExtendFile.Noctua.sln
│   ├── ExtendFile.Noctua.BuildingBlocks/
│   ├── ExtendFile.Noctua.Domain/
│   ├── ExtendFile.Noctua.Application/
│   ├── ExtendFile.Noctua.Infrastructure/
│   ├── ExtendFile.Noctua.BackgroundJobs/
│   ├── ExtendFile.Noctua.CrossCutting/
│   ├── ExtendFile.Noctua.Presentation/
│   ├── ExtendFile.Noctua.Tests/
│   ├── CLAUDE.md
│   └── README.md
├── noctua-frontend/           ← SPA React/Vite — ver [[Frontend]]
│   ├── src/
│   ├── CLAUDE.md
│   └── package.json
├── docs/                      ← este vault do Obsidian
├── prototipo/                 ← esboço visual (index.html)
├── openspec/                  ← specs e mudanças (mesmo fluxo do Kerdos)
│   ├── specs/
│   └── changes/
├── scripts/
│   ├── dev.sh                 ← sobe backend (dotnet watch) e frontend (vite) juntos
│   ├── build.sh               ← build do frontend → copia para Presentation/wwwroot → dotnet publish
│   └── install-service.sh     ← registra launchd (macOS) / systemd (Linux)
├── .github/workflows/ci.yml   ← build + testes dos dois lados
├── CLAUDE.md                  ← visão do monorepo e links para os CLAUDE.md de cada lado
├── README.md
├── LICENSE
└── .gitignore
```

## Regras do monorepo
- Backend e frontend **não compartilham código**; o contrato entre eles é a API `/api/v1` e os eventos do hub.
- Tipos do frontend (`*Response`, `*Payload`) são mantidos à mão, como no Kerdos.
- Um PR pode mexer nos dois lados quando a mudança é de ponta a ponta.
- O build final é **um artefato**: o backend publicado com o frontend em `wwwroot`. Ver [[ADR-04 Processo único servindo API e frontend]].
