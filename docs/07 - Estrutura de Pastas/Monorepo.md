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
│   ├── README.md
│   └── package.json
├── docs/                      ← este vault do Obsidian
├── prototipo/                 ← esboço visual (index.html)
├── openspec/                  ← specs e mudanças (mesmo fluxo do Kerdos)
│   ├── specs/
│   ├── changes/
│   ├── ordem-de-execucao.md
│   └── proposta-frontend.md
├── install.sh / install.command / install.cmd   ← instalador (.command: duplo clique no macOS): compila, copia, registra para iniciar com o sistema e abre
├── uninstall.sh / uninstall.command / uninstall.cmd
├── scripts/
│   ├── unix/                  ← macOS e Linux
│   │   ├── install.sh · uninstall.sh      ← a lógica dos instaladores (funções por etapa)
│   │   ├── build.sh           ← build do frontend → copia para wwwroot → dotnet publish (--runtime, --self-contained, --zip)
│   │   ├── dev.sh             ← sobe backend (dotnet watch) e frontend (vite) juntos
│   │   ├── install-service.sh · uninstall-service.sh   ← launchd (macOS) / systemd de usuário (Linux)
│   │   └── lib/common.sh · owl.sh   ← mensagens, confirmação, detecção de sistema, apelido no /etc/hosts · a coruja que enche enquanto instala
│   └── windows/               ← os mesmos, em PowerShell (.ps1), com tarefa agendada no lugar do serviço
│       └── lib/common.ps1 · owl.ps1
├── .github/workflows/ci.yml   ← build e testes de backend e frontend (Windows, macOS e Linux), instaladores em --dry-run e pacote win-x64
├── CLAUDE.md                  ← visão do monorepo e links para os CLAUDE.md de cada lado
├── README.md
├── LICENSE
├── dist/                      ← saída do build (gerada, fora do git)
└── .gitignore
```

## Regras do monorepo
- Backend e frontend **não compartilham código**; o contrato entre eles é a API `/api/v1` e os eventos do hub.
- Tipos do frontend (`*Response`, `*Payload`) são mantidos à mão, como no Kerdos.
- Um PR pode mexer nos dois lados quando a mudança é de ponta a ponta.
- O build final é **um artefato**: o backend publicado com o frontend em `wwwroot`. Ver [[ADR-04 Processo único servindo API e frontend]].
