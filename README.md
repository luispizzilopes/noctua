# 🦉 Noctua

Orquestrador local e open source de automações com o **Claude Code**. Cada pessoa roda a própria instância, na própria máquina, com o `claude` que ela mesma instalou e autenticou. O Noctua nunca lê, pede nem guarda credenciais da conta Claude.

## Instalar

Funciona em **macOS, Linux e Windows**. Baixe o projeto e rode o instalador de dentro dele:

```bash
./install.sh        # macOS e Linux (no Terminal, dentro da pasta do projeto)
```

No **macOS** também dá para clicar duas vezes em `install.command`. (Clicar em `install.sh` abre o arquivo num editor em vez de executar. Se o macOS reclamar de "desenvolvedor não identificado", clique com o botão direito em `install.command` → **Abrir**.)
```powershell
.\install.cmd       # Windows (clique duas vezes ou rode no terminal)
```

O instalador compila, copia o aplicativo para uma pasta fixa, **registra para iniciar junto com o sistema**, liga e abre o navegador em:

> **http://noctua.localhost:15000** (também funciona em http://127.0.0.1:15000)

`noctua.localhost` é um nome só desta máquina: não depende de internet nem de DNS, e o Noctua continua escutando apenas em `127.0.0.1`.

### O que você precisa ter
| | |
| --- | --- |
| **Claude Code** | instalado e com login feito (`claude`). O Noctua instala sem ele, mas só executa automações depois. |
| **Node.js 22.12+** | para compilar a interface. |
| **SDK do .NET 10** | para compilar o servidor. Se faltar, o instalador oferece instalar em `~/.dotnet`, sem administrador. |
| **Git** | para trabalhar com repositórios. No Windows (Git for Windows) também é necessário para os passos executarem comandos. |

### Opções úteis
- `--dry-run` (Windows: `-DryRun`): só mostra o que seria feito.
- `--yes` (`-Yes`): responde "sim" a tudo, sem perguntas.
- `--no-hosts` (`-NoHosts`): não grava `noctua.localhost` no arquivo hosts (Chrome, Edge e Firefox resolvem sozinhos; o apelido ajuda curl e Safari).
- `--no-open` (`-NoOpen`): não abre o navegador no fim.
- Rodar o instalador de novo **atualiza** o Noctua sem mexer nos seus dados.

### Remover
```bash
./uninstall.sh      # macOS e Linux (no macOS também: uninstall.command)
```
```powershell
.\uninstall.cmd     # Windows
```
Seus dados (`~/.noctua`: banco, segredos e logs) ficam; para apagá-los junto, use `--purge` (`-Purge`).

## Documentação
Comece por [`docs/00 - Início.md`](docs/00%20-%20In%C3%ADcio.md). Para desenvolver: [`CLAUDE.md`](CLAUDE.md), `scripts/unix/dev.sh` (Windows: `scripts\windows\dev.ps1`) e [Plataformas](docs/02%20-%20Regras%20de%20neg%C3%B3cio/Plataformas.md).
