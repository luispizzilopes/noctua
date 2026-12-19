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

## Instalar no Windows
Requisitos: Claude Code (de preferência o instalador nativo, que cria `claude.exe`) já autenticado, Git for Windows, PowerShell 5.1 ou superior, e `LongPathsEnabled` ligado.

```powershell
scripts\build.ps1 -Runtime win-x64 -SelfContained   # gera dist\noctua
scripts\install-service.ps1                          # tarefa agendada "Noctua" ao fazer logon
scripts\uninstall-service.ps1                        # remove a tarefa, mantém ~\.noctua
```

- `install-service.ps1 -DryRun` mostra o que seria criado; `-NoStart` só cria a tarefa; `-DataHome` muda a pasta de dados.
- A tarefa inicia só **depois do logon**: sem sessão aberta o Noctua não roda, e o alerta de horários perdidos (RN-L07) continua valendo.
- Desenvolvimento: `scripts\dev.ps1` sobe backend e frontend.

Relacionado: [[Limites e concorrência]], [[Permissões e segurança]], [[ADR-11 Iniciar com o sistema no Windows por tarefa agendada]]
