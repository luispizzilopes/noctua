## Context

Hoje o código tem ramos por sistema só em `NoctuaPaths` (chmod), `FolderPickerService`, `OsNotifiers` e `ServiceRegistrationDetector`; o resto assume macOS/Linux. Motivação e escopo: ver `proposal.md`. O backend é .NET 10 e roda como um processo local com o frontend em `wwwroot` (ADR-04). O Claude Code é sempre chamado sem shell, com argumentos separados e a instrução por stdin, o que evita problemas de aspas no Windows. O Claude Code usa a credencial da conta do usuário, então o Noctua precisa rodar como esse usuário.

## Goals / Non-Goals

**Goals:** mesma experiência e mesmas garantias de segurança no Windows 10/11 (x64 e arm64); nenhum comportamento de macOS e Linux muda; tudo verificável por teste automatizado ou por CI.

**Non-Goals:** instalador gráfico (MSI/MSIX); Windows Service como `LocalSystem`; assinatura de código; suporte ao Windows 8 ou anterior; mudar o formato de importação e exportação.

## Decisions

- **Resolver executáveis em um serviço único (`ExecutableLocator`).** Ordem: caminho configurado, `PATH` com as extensões de `PATHEXT` no Windows (`.exe`, `.cmd`, `.bat`), depois locais conhecidos (`~\.local\bin\claude.exe`, `%APPDATA%\npm`). `ClaudeProcess`, `GitProcess` e `GhCliService` passam a usar o caminho resolvido. Um `.cmd` não pode ser iniciado sem shell, e passar por `cmd.exe` deixaria `%`, `&` e quebras de linha dos argumentos (o prompt de sistema do assistente é um argumento) serem interpretados. Por isso o atalho do npm é **desembrulhado**: lê-se o que ele chama (`node` + script `.js`, ou um `.exe`) e isso é executado direto, com os argumentos separados. Se o atalho não puder ser desembrulhado, ele não é executado e o usuário recebe a mensagem de CLI não encontrado. Alternativas descartadas: `cmd.exe /c` (risco de injeção por argumento), `UseShellExecute=true` (perde stdin/stdout redirecionados) e exigir só `claude.exe` (quebra quem instalou por npm).
- **Pastas sensíveis por sistema, com a mesma classe.** `SensitivePathPolicy` ganha as listas do Windows (sistema: `%SystemRoot%`, `%ProgramFiles%`, `%ProgramFiles(x86)%`, `%ProgramData%`; credenciais: `%APPDATA%\GitHub CLI`, `%APPDATA%\gcloud`, `%LOCALAPPDATA%\Microsoft\Credentials`, `%APPDATA%\Microsoft\Credentials`, `%APPDATA%\Microsoft\Protect`, além de `.ssh`, `.aws` etc. no home). As listas são montadas a partir de variáveis de ambiente e de `Environment.SpecialFolder`, não de literais, e a comparação já é `OrdinalIgnoreCase`. A raiz do disco (`C:\`) já é tratada por `Path.GetPathRoot`.
- **Comparação de caminhos por uma função só.** Um `PathComparison.ForCurrentSystem` (ignora maiúsculas no Windows e no macOS, diferencia no Linux) substitui os `StringComparison.Ordinal` e `StartsWith(root + DirectorySeparatorChar)` de `RunScratch`, `ClaudeStepRunner` e `RenderInstructionStep`; `ContextFilePolicy` passa a usá-la.
- **Iniciar com o sistema: tarefa agendada ao fazer logon.** `Register-ScheduledTask` com gatilho `AtLogOn`, `LogonType Interactive` e `RunLevel Limited`, reinício por `RestartCount`/`RestartInterval` e `ExecutionTimeLimit` ilimitado. Roda como o usuário que instalou e não pede administrador. Alternativa descartada: Windows Service, que roda como `LocalSystem` por padrão, não enxerga o `claude` autenticado do usuário e exigiria senha ou conta dedicada. A detecção (`ServiceRegistrationDetector`) consulta a tarefa por `schtasks /Query /TN Noctua /XML` e informa o mecanismo "tarefa agendada". Limitação aceita: só inicia depois do logon, não no boot sem sessão.
- **Scripts `.ps1` paralelos aos `.sh`.** `dev.ps1`, `build.ps1`, `install-service.ps1`, `uninstall-service.ps1` com as mesmas opções (`-Dir`, `-DataHome`, `-NoStart`, `-DryRun`). Exigem PowerShell 5.1+ (já presente no Windows). Os `.sh` ficam em `scripts/unix/` e os `.ps1` em `scripts/windows/`, com os mesmos nomes.
- **Toast sem dependências.** `WindowsNotifier` chama `powershell -NoProfile -EncodedCommand` com um script que usa `Windows.UI.Notifications.ToastNotificationManager`; título e mensagem vão por variável de ambiente ou por parâmetro codificado, nunca interpolados no script. Alternativa descartada: módulo `BurntToast` (dependência a instalar) e pacote NuGet de toast (acopla ao TFM `windows`).
- **Limpeza com nova tentativa.** Um `RobustDirectory.Delete` limpa o atributo somente leitura, tenta até N vezes com espera crescente e devolve o que sobrou em vez de lançar exceção; `WorktreeManager.DiscardLeftoverAsync` e `RunScratch` o usam. `git worktree remove --force` continua sendo a primeira tentativa.
- **Caminhos longos em duas pontas.** Manifesto do aplicativo com `longPathAware` e `-c core.longpaths=true` em todas as chamadas ao git feitas pelo Noctua. O registro `LongPathsEnabled` do Windows é requisito documentado; o `PlatformInfo` lê o valor e o estado da instância avisa quando está desligado.
- **Chaves do DataProtection.** No Windows, `ProtectKeysWithDpapi()` (escopo do usuário) e ACL da pasta `keys` herdada removida, só o usuário atual com controle total. No macOS e no Linux fica como está (`chmod 700`). A chamada fica atrás de `OperatingSystem.IsWindows()`; é preciso o pacote `Microsoft.AspNetCore.DataProtection.Extensions` ou o equivalente já incluído no framework. Migração: chaves existentes em XML aberto são lidas e recriptografadas na próxima rotação; em instalação nova no Windows nada a migrar.
- **Comandos dos passos e Git Bash.** O Claude Code no Windows executa comandos pelo Git Bash. Um `PlatformInfo` (serviço novo, `IPlatformInfo`) checa a presença do Git for Windows pelo mesmo localizador de executáveis e expõe o resultado no estado da instância (`warnings`); a ativação de automações com comandos liberados é impedida com mensagem clara se faltar (`ActivationContext.ShellReady`). O `ClaudeEnvironmentProbe` não muda. As regras de bloqueio continuam as mesmas, aplicadas na lista de ferramentas e comandos do Claude Code, que não dependem do sistema.
- **Fuso horário.** `FindSystemTimeZoneById` aceita IANA no Windows com ICU. Um `TimeZoneResolver` tenta o id como veio e, se falhar, converte com `TimeZoneInfo.TryConvertIanaIdToWindowsId` (e o inverso), para nunca cair em UTC em silêncio.
- **Sistema operacional no estado da instância.** `InstanceStatusResponse` ganha `operatingSystem` (`windows|macos|linux`) e `warnings` (avisos do sistema); o frontend o lê do `InstanceContext` e escolhe o exemplo. Alternativa descartada: `navigator.userAgent`, que reflete o navegador e não a máquina da instância (pode diferir ao acessar de outro dispositivo).
- **CLI falso multiplataforma.** O `FakeClaude` deixa de gerar shell script: um pequeno executável .NET (projeto `ExtendFile.Noctua.Tests.FakeClaude`) lê as fixtures `.jsonl` e imita o `claude`. Os testes usam `Path.GetTempPath()` e `Path.Combine`; os que testam recursos exclusivos (chmod, systemd) ganham um atributo que os pula com motivo.
- **Publicação e CI.** `dotnet publish -r <rid> --self-contained` por sistema, com o frontend copiado para `wwwroot` pelos scripts de build; workflow do GitHub Actions com matriz `windows-latest`, `macos-latest`, `ubuntu-latest` rodando `dotnet test` e `npm test`/`tsc`. O pacote é um `.zip` por RID, sem instalador.

## Risks / Trade-offs

- [Executar `.cmd` por `cmd.exe` reabre risco de injeção por argumento] → só caminho resolvido e argumentos fixos vão na linha de comando; tudo que vem de automações e do usuário continua por stdin ou como argumento separado já validado, e há teste com argumentos maliciosos.
- [Tarefa só inicia depois do logon] → documentado; o alerta de horários perdidos (RN-L07) continua cobrindo máquina desligada ou sem sessão.
- [Sem máquina Windows para testar à mão] → CI em Windows é pré-requisito do merge; validação manual do fluxo completo antes de declarar suporte.
- [DPAPI amarra as chaves ao usuário e à máquina: copiar `~\.noctua` para outro PC deixa os segredos ilegíveis] → documentado; mesmo comportamento de segredos já esperado, e a exportação nunca leva segredos.
- [Toast depende de APIs do Windows que mudam entre versões] → falha só é logada e a notificação continua no Noctua.
- [Listas de pastas sensíveis do Windows ficarem incompletas] → ficam em uma constante revisável com teste por entrada, e a regra de "dentro de" cobre subpastas.
- [Nome do `claude` instalado fora do `PATH`] → permitir caminho configurado na tela de configurações já existente.

## Migration Plan

Sem migração de banco. Backend e frontend entram atrás de checagem de sistema, então macOS e Linux só mudam onde se reaproveita código comum (`ExecutableLocator`, `PathComparison`, `RobustDirectory`), coberto pelos testes existentes. Reversão: remover o registro da tarefa pelo script de remoção; o restante é código inativo fora do Windows.

## Open Questions

- Pacote `.zip` simples basta para a primeira versão ou vale um instalador depois?
- A meta do CI inclui Windows arm64 (runner disponível só como imagem hospedada nova) ou só x64?
