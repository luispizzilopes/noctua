## 1. Base multiplataforma

- [x] 1.1 `ExecutableLocator` (caminho configurado, `PATH` com `PATHEXT`, locais conhecidos) e uso em `ClaudeProcess`, `GitProcess` e `GhCliService`; verificar com testes de unidade com pastas temporárias contendo `.exe`/`.cmd` simulados e mensagem de executável ausente
- [x] 1.2 Execução segura de atalho `.cmd` no Windows desembrulhando-o (roda o `.exe` ou o `node` que ele chama, sem `cmd.exe`); verificar com teste que argumentos com `&`, `"`, `%` e quebra de linha chegam literais
- [x] 1.3 `PathComparison.ForCurrentSystem` e substituição dos `Ordinal`/`StartsWith` em `RunScratch`, `ClaudeStepRunner`, `RenderInstructionStep` e `ContextFilePolicy`; verificar com testes por sistema (maiúsculas, separadores)
- [x] 1.4 `RobustDirectory.Delete` (atributo somente leitura, novas tentativas, relatório do que sobrou) em `WorktreeManager` e `RunScratch`; verificar com teste de pasta com arquivo somente leitura e com arquivo aberto
- [x] 1.5 `TimeZoneResolver` com conversão IANA ↔ Windows e uso em `InstanceTimeZoneProvider`, `InstanceSettings` e `RunTimeZone`; verificar com testes de `America/Sao_Paulo` e `E. South America Standard Time`

## 2. Segurança no Windows

- [x] 2.1 Listas de pastas sensíveis do Windows em `SensitivePathPolicy` montadas por variáveis de ambiente; verificar com teste por entrada (`C:\Windows`, Program Files, ProgramData, `%APPDATA%\GitHub CLI`, `Microsoft\Protect`) e com maiúsculas trocadas
- [x] 2.2 Chaves do DataProtection no Windows: DPAPI do usuário e ACL só do usuário na pasta `keys`; verificar em teste só-Windows que a chave não está em XML aberto e que o ACL não inclui outros usuários, e que macOS/Linux mantêm `chmod 700`
- [x] 2.3 `core.longpaths=true` em todas as chamadas ao git e manifesto `longPathAware`; verificar com teste de worktree com caminho acima de 260 caracteres (só Windows) e aviso no estado quando `LongPathsEnabled` está desligado
- [x] 2.4 Checagem do Git for Windows no `PlatformInfo`, aviso no estado da instância e impedimento de ativar automações com comandos; verificar com teste do probe com e sem git

## 3. Iniciar com o sistema e alertas

- [x] 3.1 `install-service.ps1` e `uninstall-service.ps1` (tarefa agendada ao logon, usuário atual, reinício, `-Dir`, `-DataHome`, `-NoStart`, `-DryRun`); verificar com `-DryRun` e, em máquina Windows, instalação, reinstalação sem duplicar e remoção mantendo `~\.noctua`
- [x] 3.2 Detecção no `ServiceRegistrationDetector` por `schtasks /Query` com o mecanismo "tarefa agendada"; verificar com testes usando o sonda falsa (registrada, ausente, desabilitada)
- [x] 3.3 `WindowsNotifier` (toast por `powershell -EncodedCommand`) em `OsNotifierFactory`; verificar com teste de que o texto com aspas, `$(...)` e quebras de linha é passado literal e que falha do toast só gera log
- [x] 3.4 `dev.ps1` e `build.ps1` equivalentes aos `.sh`; verificar que `build.ps1` gera `dist\noctua` com `wwwroot`

## 4. Interface

- [x] 4.1 Campo `operatingSystem` no estado da instância (backend) e no tipo do frontend; verificar com teste de integração da resposta
- [x] 4.2 Exemplos de caminho por sistema em `WorkspaceFormModal` e `PathRequestCard` a partir do `InstanceContext`, com exemplo neutro enquanto carrega; verificar com testes de componente para os três sistemas

## 5. Testes, entrega e documentação

- [ ] 5.1 `FakeClaude` como executável .NET multiplataforma, sem shell script, e testes sem `/tmp`, `/Users` nem `chmod`; verificar que a suíte inteira passa no macOS e que os testes exclusivos de outro sistema são marcados com motivo
- [x] 5.2 Publicação autocontida por RID (`win-x64`, `win-arm64`, `osx-arm64`, `osx-x64`, `linux-x64`, `linux-arm64`) com `wwwroot`; verificar que o pacote `win-x64` contém o `.exe` e sobe sem o SDK instalado
- [ ] 5.3 Workflow de CI em matriz Windows, macOS e Linux (backend e frontend); verificar que o pipeline fica verde nos três em um pull request de teste
- [x] 5.4 Documentação: guia de instalação no Windows (Claude Code, Git for Windows, `LongPathsEnabled`), atualização de RN-L07, nova regra de suporte multiplataforma e ADR "Iniciar com o sistema no Windows por tarefa agendada"; verificar links e IDs `RN-*` no vault
- [ ] 5.5 Validação manual do fluxo completo em Windows 11 (instalar, cadastrar espaço, criar automação com o assistente, executar passo com comando, receber toast, reiniciar a sessão); verificar com checklist preenchido
