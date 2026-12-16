# Noctua — Backend

API local e motor de execução do [Noctua](../docs/00%20-%20Início.md), em .NET 10.

## Requisitos

- .NET SDK 10 (`global.json`). Instalação sem sudo: `curl -sSL https://dot.net/v1/dotnet-install.sh | bash -s -- --channel 10.0`, depois `export DOTNET_ROOT="$HOME/.dotnet" PATH="$HOME/.dotnet:$PATH"`.

## Rodar

```bash
dotnet tool restore
dotnet run --project ExtendFile.Noctua.Presentation
curl http://127.0.0.1:15000/api/v1/instance/health
```

Ou `../scripts/dev.sh` para subir backend e frontend juntos.

Os dados ficam em `~/.noctua/` (banco `noctua.db`, `logs/`, `tmp/`, `worktrees/`, `keys/`). Para usar outra pasta: `NOCTUA_HOME=/caminho dotnet run ...`.

## Testes

```bash
dotnet test ExtendFile.Noctua.sln
```

Detalhes de arquitetura e convenções em [CLAUDE.md](CLAUDE.md).
