# Noctua — Backend

API local e motor de execução do [Noctua](../docs/00%20-%20Início.md), em .NET 10.

## Requisitos

- .NET SDK 10 (`global.json`). Instalação sem sudo: `curl -sSL https://dot.net/v1/dotnet-install.sh | bash -s -- --channel 10.0`, depois `export DOTNET_ROOT="$HOME/.dotnet" PATH="$HOME/.dotnet:$PATH"`.

## Rodar

```bash
dotnet tool restore
dotnet run --project ExtendFile.Noctua.Presentation


# Primeira vez: gera o token de acesso (mostrado uma única vez; guarde-o)
curl -X POST http://127.0.0.1:15000/api/v1/instance/setup
curl -H "Authorization: Bearer nct_..." http://127.0.0.1:15000/api/v1/instance/status
```

Sem token? Nada a fazer: a interface pede um sozinha (`POST /api/v1/instance/session`). Para apagar todos os tokens pelo terminal: `dotnet run --project ExtendFile.Noctua.Presentation -- --reset-token`.

Ou `../scripts/unix/dev.sh` (Windows: `..\scripts\windows\dev.ps1`) para subir backend e frontend juntos. Como instalar e iniciar com o sistema em cada sistema: [Plataformas](../docs/02%20-%20Regras%20de%20neg%C3%B3cio/Plataformas.md).

Os dados ficam em `~/.noctua/` (banco `noctua.db`, `logs/`, `tmp/`, `worktrees/`, `keys/`). Para usar outra pasta: `NOCTUA_HOME=/caminho dotnet run ...`.

## Testes

```bash
dotnet test ExtendFile.Noctua.sln
```

Detalhes de arquitetura e convenções em [CLAUDE.md](CLAUDE.md).
