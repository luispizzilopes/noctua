# Noctua

Deixe o Claude Code trabalhando enquanto você dorme. O Noctua roda automações em segundo plano, por horário ou encadeadas em cascata.

O nome vem da *Athene noctua*, a coruja: ela trabalha de madrugada e deixa o resultado pronto pela manhã.

## O que dá para automatizar

- Pesquisas na web em horários definidos ou a cada intervalo.
- Coleta de dados e atualização de planilhas.
- Criação e alteração de arquivos.
- Mudanças de código em repositório local, com testes, terminando em branch ou PR para você revisar, nunca em merge direto.
- Qualquer instrução livre, com as permissões liberadas por você.
- Tudo isso em etapas, com condições, repetição por item, atrasos e pontos de aprovação.

Exemplo real: todo dia às 00:00 pesquisar novidades de apps financeiros, planejar as mais relevantes e abrir um PR. De manhã, o PR já está aberto para você revisar, com o resumo da pesquisa.

## Como funciona

- **Local.** Cada pessoa roda a própria instância, na própria máquina. Não existe versão hospedada, e nenhum dado ou resultado sai do computador, exceto o que o próprio Claude Code enviar ao executar.
- **O Noctua orquestra, o Claude executa.** O Noctua decide quando rodar, com quais instruções, permissões e modelo. O trabalho em si é do `claude` que você já instalou e autenticou.
- **Sem credenciais.** O Noctua não lê, não pede e não guarda credenciais da conta Claude.
- **Seguro por padrão.** Uma automação nova começa com o mínimo de permissões.
- **Open source** (MIT), para macOS, Linux e Windows.

A instância escuta somente em `127.0.0.1:15000` e também responde em `http://noctua.internal:15000` quando o nome está no arquivo hosts (o instalador oferece gravá-lo).

## Sumário

1. [Requisitos](#1-requisitos)
2. [Instalação](#2-instalação)
3. [Primeiro acesso](#3-primeiro-acesso)
4. [Operação](#4-operação)
5. [Atualização](#5-atualização)
6. [Desinstalação](#6-desinstalação)
7. [Solução de problemas](#7-solução-de-problemas)
8. [Desenvolvimento](#8-desenvolvimento)
9. [Documentação](#9-documentação)

## 1. Requisitos

O instalador baixa o pacote já compilado, então **não exige Node.js nem .NET**. O que falta de Claude Code e Git ele instala, com a sua confirmação.

| Item | Para quê | O instalador |
| --- | --- | --- |
| Claude Code, com login feito | Executar as automações | Instala pelo instalador oficial da Anthropic (sem administrador). O login é com você: rode `claude` uma vez no terminal. O Noctua nunca lê suas credenciais. |
| Git | Espaços de trabalho que são repositórios | No Windows instala o Git for Windows via `winget` (o Claude Code executa os comandos dos passos por ele). No macOS e no Linux só avisa. |
| PowerShell 5.1 ou superior | Instalador no Windows | Já vem no Windows 10 e 11. |

Node.js 22.12+ e SDK do .NET 10 só são necessários com `--build` / `-Build` (compilar a partir do código).

Confira o que já está instalado:

```bash
git --version
claude --version
claude auth status
```

No Windows, para caminhos longos o sistema precisa ter `LongPathsEnabled` ligado. Sem isso, a tela de estado da instância mostra um aviso.

## 2. Instalação

### Instalação rápida (recomendada)

- **Windows:** baixe [`Instalar-Noctua.cmd`](https://github.com/luispizzilopes/noctua/releases/latest/download/Instalar-Noctua.cmd) e dê dois cliques. Ou, no PowerShell: `irm https://raw.githubusercontent.com/luispizzilopes/noctua/main/scripts/windows/get.ps1 | iex`
- **macOS:** baixe [`Instalar-Noctua.command`](https://github.com/luispizzilopes/noctua/releases/latest/download/Instalar-Noctua.command) e dê dois cliques (botão direito → **Abrir** se o sistema avisar). Ou, no Terminal: `curl -fsSL https://raw.githubusercontent.com/luispizzilopes/noctua/main/scripts/unix/get.sh | bash`
- **Linux:** o mesmo `curl ... | bash` acima.

Leva cerca de um minuto: baixa o pacote (~50 MB), instala o que faltar e abre o Noctua. Os passos abaixo são para quem clonou o repositório.

### Passo 1. Obter o projeto

```bash
git clone https://github.com/luispizzilopes/noctua.git
cd noctua
```

Também funciona baixar o ZIP do repositório e extrair. Os passos seguintes partem da pasta do projeto.

### Passo 2. Simular (opcional)

O modo de simulação lista cada etapa sem alterar nada na máquina.

```bash
./install.sh --dry-run --yes        # macOS e Linux
```
```powershell
.\install.cmd -DryRun -Yes   # Windows
```

### Passo 3. Executar o instalador

macOS e Linux, no Terminal, dentro da pasta do projeto:

```bash
./install.sh
```

No macOS também é possível dar dois cliques em `install.command`. Se o sistema avisar de "desenvolvedor não identificado", clique com o botão direito no arquivo e escolha **Abrir**. Dar dois cliques em `install.sh` abre o arquivo num editor em vez de executá-lo.

Windows, no terminal ou com dois cliques:

```powershell
.\install.cmd
```

O `install.cmd` chama o `scripts\windows\install.ps1` sem exigir que você libere a execução de scripts no PowerShell.

### Passo 4. Acompanhar as etapas

O instalador executa, nesta ordem:

| # | Etapa | O que acontece |
| --- | --- | --- |
| 1 | Requisitos | Oferece instalar o Claude Code e (no Windows) o Git se faltarem. |
| 2 | Pacote | Baixa o pacote pronto da última release e extrai em `dist/noctua`. Com `--build`, compila a partir do código (leva minutos e exige Node e .NET). |
| 3 | Cópia | Para a instância em execução, se houver, e troca a pasta do aplicativo de uma vez, para nunca ficar meio instalado. |
| 4 | Início com o sistema | Registra o Noctua para subir no login e o liga agora. |
| 5 | Nome local | Pergunta se pode gravar `127.0.0.1 noctua.internal` no arquivo hosts (pede senha de administrador). |
| 6 | Conferência | Espera até 60 s a instância responder e imprime o resumo. |
| 7 | Navegador | Abre `http://noctua.internal:15000` (ou `http://127.0.0.1:15000`, se o nome não foi gravado). |

Num terminal, o instalador mostra uma **coruja que vai sendo preenchida** conforme as etapas avançam. Quando há um aviso ou uma pergunta (por exemplo, a do arquivo hosts), a coruja para e some, a mensagem aparece, e ela volta a carregar de onde estava. A saída dos comandos longos (compilação, cópia) fica escondida e só aparece se algum falhar. Sem terminal (CI, redirecionamento) ou com `NOCTUA_OWL=0`, a saída é só o texto de cada etapa.

Nada roda como administrador, exceto a gravação opcional no arquivo hosts, que só acontece com a sua confirmação. Recusar essa etapa não impede o uso, mas `noctua.internal` não é resolvido por nenhum navegador sem a entrada no hosts; sem ela, use `http://127.0.0.1:15000`.

### Passo 5. Onde cada coisa fica

| | macOS | Linux | Windows |
| --- | --- | --- | --- |
| Aplicativo | `~/Library/Application Support/Noctua` | `~/.local/share/noctua` | `%LOCALAPPDATA%\Noctua` |
| Início com o sistema | agente do launchd `dev.noctua` | serviço de usuário do systemd `noctua` | tarefa agendada `Noctua` (ao fazer logon) |
| Dados | `~/.noctua` | `~/.noctua` | `%USERPROFILE%\.noctua` |

Em todos os sistemas os dados ficam em `noctua.db` (banco SQLite), `logs/`, `keys/` (chaves dos segredos), `tmp/` e `worktrees/`. Para usar outra pasta de dados, passe `--home` ao instalador ou defina `NOCTUA_HOME`.

### Opções do instalador

`./install.sh --help` lista todas. No Windows, os nomes equivalentes são parâmetros do PowerShell.

| macOS e Linux | Windows | Efeito |
| --- | --- | --- |
| `--dry-run` | `-DryRun` | Só mostra o que seria feito. |
| `--yes` | `-Yes` | Responde "sim" a todas as perguntas. |
| `--prefix DIR` | `-Prefix` | Pasta onde o aplicativo é instalado. |
| `--home DIR` | `-DataHome` | Pasta de dados (padrão: `NOCTUA_HOME` ou `~/.noctua`). |
| `--no-hosts` | `-NoHosts` | Não grava `noctua.internal` no arquivo hosts. |
| `--no-open` | `-NoOpen` | Não abre o navegador no final. |
| `--no-start` | `-NoStart` | Instala, mas só liga no próximo login. |
| `--build` | `-Build` | Compila a partir do código em vez de baixar o pacote. |
| `--version TAG` | `-Version` | Versão do pacote (padrão: a última release). |
| `--package ARQ` | `-Package` | Instala de um pacote local, sem baixar. |
| `--skip-build` | `-SkipBuild` | Reaproveita o `dist/noctua` já gerado. |
| `--linger` | — | Linux: inicia no boot, mesmo sem login. |

## 3. Primeiro acesso

1. Abra `http://noctua.internal:15000` (ou `http://127.0.0.1:15000`).
2. Não há cadastro nem senha. A interface pede um token de acesso local à própria instância e entra sozinha. O token fica no `localStorage` do navegador, por origem: ao abrir por outro endereço, a interface pede um token novo.
3. Se aparecer "Instância indisponível", o servidor não respondeu. Veja a [solução de problemas](#7-solução-de-problemas).
4. Em **Configurações**, confira o acesso ao Claude Code. Sem o `claude` instalado e autenticado, nenhuma automação executa.

Para usar a API direto (por exemplo, com `curl`), gere um token uma única vez e guarde-o:

```bash
curl -X POST http://127.0.0.1:15000/api/v1/instance/setup
curl -H "Authorization: Bearer nct_..." http://127.0.0.1:15000/api/v1/instance/status
```

Todas as rotas exigem o token, exceto `POST /api/v1/instance/setup` e `GET /api/v1/instance/status/public`. Detalhes em [`noctua-backend/README.md`](noctua-backend/README.md).

## 4. Operação

O Noctua sobe sozinho no login. Para consultar e controlar manualmente:

**macOS**

```bash
launchctl print gui/$(id -u)/dev.noctua                                   # estado
launchctl bootout gui/$(id -u)/dev.noctua                                 # parar
launchctl bootstrap gui/$(id -u) ~/Library/LaunchAgents/dev.noctua.plist  # iniciar
tail -f ~/.noctua/logs/service.err.log
```

**Linux**

```bash
systemctl --user status noctua
systemctl --user stop noctua
systemctl --user start noctua
journalctl --user -u noctua -f
```

**Windows (PowerShell)**

```powershell
Get-ScheduledTask -TaskName Noctua
Stop-ScheduledTask -TaskName Noctua
Start-ScheduledTask -TaskName Noctua
```

No Windows, a tarefa inicia depois do logon: sem sessão aberta, o Noctua não roda. No Linux, `--linger` faz o serviço subir no boot.

Verificação rápida de que a instância está de pé:

```bash
curl http://127.0.0.1:15000/api/v1/instance/status/public
```

Os registros de execução ficam em `~/.noctua/logs/*.jsonl`.

## 5. Atualização

Rode o instalador de novo (ele baixa a última versão). Ele para a instância, troca os arquivos e liga outra vez, sem mexer em `~/.noctua`.

```bash
./install.sh        # Windows: .\install.cmd
```

### Publicar uma versão (mantenedores)

`scripts/unix/release.sh --upload v1.0.0` compila os pacotes de todos os sistemas (funciona a partir de qualquer um deles) e os envia para a release no GitHub com o `gh`. É o que o instalador baixa.

As migrations do banco são aplicadas automaticamente na inicialização.

## 6. Desinstalação

```bash
./uninstall.sh      # macOS e Linux (no macOS também: uninstall.command)
```
```powershell
.\uninstall.cmd     # Windows
```

Isso remove o aplicativo e o registro de início com o sistema. Os dados em `~/.noctua` (banco, segredos e logs) são mantidos.

| macOS e Linux | Windows | Efeito |
| --- | --- | --- |
| `--purge` | `-Purge` | Apaga também os dados, com confirmação. |
| `--keep-hosts` | `-KeepHosts` | Mantém `noctua.internal` no arquivo hosts. |
| `--dry-run` | `-DryRun` | Só mostra o que seria feito. |
| `--yes` | `-Yes` | Responde "sim" a todas as perguntas. |

Apagar os dados é irreversível. Copiar `~/.noctua` para outro computador ou usuário não migra os segredos: as chaves que os decifram são do usuário que os criou.

## 7. Solução de problemas

| Sintoma | Causa provável | O que fazer |
| --- | --- | --- |
| "Falta o Node.js 22.12 ou superior" | Node ausente ou antigo | Instale em [nodejs.org](https://nodejs.org) e rode o instalador de novo. |
| O instalador pergunta se pode instalar o .NET | SDK 10 não encontrado | Aceite (instala em `~/.dotnet`, sem administrador) ou instale o SDK em [dot.net](https://dot.net). |
| "O Noctua não respondeu em 60 s" | O servidor não subiu | Leia `~/.noctua/logs/service.err.log` (macOS), `journalctl --user -u noctua` (Linux) ou a pasta `logs` dos dados (Windows). Verifique se a porta 15000 está livre. |
| Automação não executa | `claude` ausente ou sem login | Instale o Claude Code, rode `claude` uma vez para entrar e confira em **Configurações**. |
| Passos com comandos bloqueados no Windows | Git for Windows ausente | Instale o Git for Windows e rode o instalador de novo. |
| `noctua.internal` não abre | Sem entrada no arquivo hosts | Use `http://127.0.0.1:15000` ou adicione `127.0.0.1 noctua.internal` ao hosts. |
| Interface volta para a tela de acesso | Token recusado ou apagado | Recarregue: a interface obtém outro sozinha. Para invalidar todos os tokens: `dotnet run --project noctua-backend/ExtendFile.Noctua.Presentation -- --reset-token`. |
| Caminhos longos falham no Windows | `LongPathsEnabled` desligado | Ligue a política de caminhos longos do Windows. |

## 8. Desenvolvimento

Pré-requisitos: os mesmos do instalador (Node.js 22.12+, SDK do .NET 10 e Git).

```bash
scripts/unix/dev.sh        # backend (dotnet watch, 127.0.0.1:15000) + frontend (Vite, localhost:5173)
scripts/windows/dev.ps1    # o mesmo no Windows
```

O Swagger fica em `http://127.0.0.1:15000/swagger` (somente em desenvolvimento).

Testes:

```bash
dotnet test noctua-backend/ExtendFile.Noctua.sln
npm --prefix noctua-frontend test
```

Pacote final, com um único processo (backend publicado com a interface em `wwwroot`):

```bash
scripts/unix/build.sh [--runtime RID] [--self-contained] [--zip]    # saída em dist/noctua
scripts\windows\build.ps1 -Runtime win-x64 -SelfContained -Zip
```

O CI (`.github/workflows/ci.yml`) compila e testa backend e frontend em Windows, macOS e Linux, executa os instaladores em modo de simulação e gera o pacote `win-x64`.

### Estrutura do repositório

```
noctua/
├── noctua-backend/    API e motor de execução (.NET 10, Clean Architecture + DDD + CQRS)
├── noctua-frontend/   Interface (React, TypeScript, Vite)
├── docs/              Regras de negócio, arquitetura e ADRs (vault Obsidian)
├── openspec/          Especificações e mudanças planejadas
├── prototipo/         Esboço visual em HTML
├── scripts/           unix/ e windows/: dev, build, instalador e serviço
└── install.*          Atalhos para o instalador (uninstall.* remove)
```

Backend e frontend não compartilham código. O contrato entre eles é a API `/api/v1` e o hub SignalR `/hubs/noctua`.

## 9. Documentação

| Assunto | Onde |
| --- | --- |
| Regras de negócio (IDs `RN-*`), arquitetura e decisões | [`docs/00 - Início.md`](docs/00%20-%20In%C3%ADcio.md) |
| Diferenças por sistema operacional | [`docs/02 - Regras de negócio/Plataformas.md`](docs/02%20-%20Regras%20de%20neg%C3%B3cio/Plataformas.md) |
| Backend: execução, configuração e testes | [`noctua-backend/README.md`](noctua-backend/README.md) |
| Frontend: execução, scripts e estrutura | [`noctua-frontend/README.md`](noctua-frontend/README.md) |
| Convenções de código | [`CLAUDE.md`](CLAUDE.md), `noctua-backend/CLAUDE.md`, `noctua-frontend/CLAUDE.md` |

Ao implementar uma regra de negócio, cite o ID `RN-*` no commit e no PR.

## Licença

[MIT](LICENSE)
