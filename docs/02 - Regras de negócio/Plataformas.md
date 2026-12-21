---
tags: [noctua, regras]
prefixo: RN-O
---
# Plataformas

O Noctua roda em **Windows 10/11, macOS e Linux**, com as mesmas regras e as mesmas garantias de segurança. Esta página reúne o que muda de um sistema para outro.

## Regras
- **RN-O01.** `claude`, `git` e `gh` são procurados pelo caminho configurado e depois no `PATH`. No Windows valem `.exe` e os atalhos `.cmd` do npm; o atalho é desembrulhado (roda o `.exe` ou o `node` que ele chama), nunca passado por `cmd.exe`, para o texto dos prompts não ser interpretado por um shell. Executável ausente vira mensagem clara, não exceção.
- **RN-O02.** As pastas sensíveis (RN-P01) incluem no Windows `C:\Windows`, `Program Files`, `Program Files (x86)` e `ProgramData`, e as credenciais em `%APPDATA%` e `%LOCALAPPDATA%` (GitHub CLI, gcloud, `Microsoft\Credentials`, `Microsoft\Protect`, `Microsoft\Vault`). As pastas vêm das variáveis de ambiente e a comparação ignora maiúsculas.
- **RN-O03.** A comparação de caminhos dentro do Noctua segue o sistema de arquivos: não diferencia maiúsculas no Windows e no macOS e diferencia no Linux.
- **RN-O04.** Limpar worktrees e pastas temporárias nunca derruba uma execução: arquivos somente leitura (objetos do `.git`) são liberados e arquivos em uso são tentados de novo; o que sobrar é registrado no log e removido na próxima limpeza.
- **RN-O05.** No Windows o git roda com `core.longpaths` e o aplicativo é "ciente de caminhos longos". O sistema também precisa ter `LongPathsEnabled`; sem isso o estado da instância avisa.
- **RN-O06.** As chaves que decifram os segredos (RN-P10) ficam numa pasta só do usuário em todos os sistemas; no Windows também são cifradas pelo DPAPI do usuário. Copiar `~\.noctua` para outro computador ou usuário deixa os segredos ilegíveis.
- **RN-O07.** No Windows o Claude Code executa os comandos dos passos pelo Git Bash, então o **Git for Windows** é requisito. Sem ele o estado da instância avisa e uma automação com comandos liberados não pode ser ativada. As regras de comandos permitidos e de bloqueio (`git push`, `gh pr`) valem igual.
- **RN-O08.** A instância informa seu sistema (`windows`, `macos` ou `linux`) e a interface mostra exemplos de caminho nesse formato. O fuso horário aceita identificadores IANA e do Windows em qualquer sistema.
- **RN-O09.** Iniciar com o sistema (RN-L07): `launchd` no macOS, `systemd` de usuário no Linux e **tarefa agendada ao fazer logon** no Windows, sempre com o usuário que instalou.
- **RN-O10.** A instância responde também pelo nome local **`noctua.internal`** (`http://noctua.internal:15000`), sem nenhum DNS externo: `.internal` é um sufixo reservado para uso privado e não é resolvido sozinho, então o instalador, se a pessoa aceitar, grava `127.0.0.1 noctua.internal # noctua` no arquivo hosts. Sem essa entrada o nome não abre e o endereço `http://127.0.0.1:15000` continua valendo; o instalador só abre o nome no navegador quando a entrada existe. É um nome **fixo e único**: o `HostGuard` e a checagem de `Origin` aceitam só `noctua.internal` na porta da instância, nunca outro subdomínio, então a proteção contra DNS rebinding (RN-P09) continua valendo. O Noctua continua escutando só em `127.0.0.1`; o nome não abre acesso pela rede. O token fica por origem no navegador: ao abrir por um nome novo, a interface pede o dela sozinha.
- **RN-O11.** O **instalador** (`install.sh`, `install.command` para duplo clique no macOS, e `install.cmd`, que chamam `scripts/unix/install.sh` e `scripts/windows/install.ps1`) compila o projeto baixado, copia o resultado para uma pasta fixa (macOS `~/Library/Application Support/Noctua`, Linux `~/.local/share/noctua`, Windows `%LOCALAPPDATA%\Noctua`), registra o início com o sistema (RN-O09), liga e abre o navegador. Rodar de novo atualiza (para, troca os arquivos e liga), sem tocar nos dados. O desinstalador (`uninstall.sh`, `uninstall.command` e `uninstall.cmd`) remove tudo, menos os dados, que só saem com `--purge`/`-Purge` e confirmação. Nada é feito como administrador, exceto o apelido no arquivo hosts, que só é gravado com a confirmação da pessoa.

## Instalar (todos os sistemas)
Requisitos para compilar: **Node.js 22.12+** e o **SDK do .NET 10** (se faltar, o instalador oferece instalar o .NET em `~/.dotnet`, sem administrador). Para as automações funcionarem: **Claude Code** instalado e com login feito; no Windows, também o **Git for Windows**.

```bash
./install.sh            # macOS e Linux (no macOS, também install.command com duplo clique)
.\install.cmd           # Windows
```

Ao final o Noctua está rodando, inicia com o sistema e abre em `http://noctua.internal:15000`. Opções (macOS e Linux; entre parênteses, o equivalente no Windows): `--dry-run` (`-DryRun`) mostra o que seria feito, `--yes` (`-Yes`) responde sim a tudo, `--prefix` (`-Prefix`) muda a pasta do aplicativo, `--home` (`-DataHome`) muda a pasta de dados, `--no-hosts` (`-NoHosts`) não grava o apelido, `--no-open` (`-NoOpen`) não abre o navegador, `--no-start` (`-NoStart`) instala sem ligar agora, `--skip-build` (`-SkipBuild`) usa o `dist/noctua` já gerado e, só no Linux, `--linger` inicia no boot mesmo sem login. Para remover: `./uninstall.sh` ou `.\uninstall.cmd`, com `--purge` (`-Purge`) para apagar os dados e `--keep-hosts` (`-KeepHosts`) para manter o apelido no arquivo hosts.

## Instalar no Windows, passo a passo (manual)
Requisitos: Claude Code (de preferência o instalador nativo, que cria `claude.exe`) já autenticado, Git for Windows, PowerShell 5.1 ou superior, e `LongPathsEnabled` ligado.

```powershell
scripts\windows\build.ps1 -Runtime win-x64 -SelfContained   # gera dist\noctua
scripts\windows\install-service.ps1                          # tarefa agendada "Noctua" ao fazer logon
scripts\windows\uninstall-service.ps1                        # remove a tarefa, mantém ~\.noctua
```

- `install-service.ps1 -DryRun` mostra o que seria criado; `-NoStart` só cria a tarefa; `-DataHome` muda a pasta de dados.
- A tarefa inicia só **depois do logon**: sem sessão aberta o Noctua não roda, e o alerta de horários perdidos (RN-L07) continua valendo.
- Desenvolvimento: `scripts\windows\dev.ps1` (macOS e Linux: `scripts/unix/dev.sh`) sobe backend e frontend.

Relacionado: [[Limites e concorrência]], [[Permissões e segurança]], [[ADR-11 Iniciar com o sistema no Windows por tarefa agendada]]
