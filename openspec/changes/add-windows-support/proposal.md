## Why

O Noctua nasceu para macOS e Linux. No Windows o backend e o frontend sobem, mas o uso real quebra ou fica incompleto: o `claude` instalado por npm (`claude.cmd`) não é encontrado, as pastas sensíveis do Windows não são protegidas, não há como iniciar com o sistema, não há alerta nativo, a limpeza de worktrees falha com arquivos somente leitura, a pasta de chaves não tem proteção e a suíte de testes nem roda. Quem usa Windows precisa ter a mesma experiência e as mesmas garantias de segurança (RN-L07, RN-P*) que os demais.

## What Changes

- **Localização dos executáveis**: `claude`, `git` e `gh` passam a ser resolvidos por nome, caminho configurado ou busca no `PATH`, aceitando `.exe` e `.cmd` no Windows, com mensagem clara quando não são achados.
- **Pastas sensíveis do Windows**: a política de pastas sensíveis passa a proteger `C:\Windows`, `Program Files`, `Program Files (x86)`, `ProgramData` e as credenciais em `%APPDATA%` e `%LOCALAPPDATA%` (GitHub CLI, gcloud, `Microsoft\Credentials`, `Microsoft\Protect`), além do que já protege no home.
- **Iniciar com o sistema no Windows**: tarefa agendada ao fazer logon (`schtasks`), no usuário que instalou, com scripts `.ps1` de instalação e remoção, e detecção no backend (RN-L07).
- **Scripts em PowerShell**: equivalentes de `dev`, `build`, `install-service` e `uninstall-service`.
- **Alerta nativo no Windows**: notificador de toast do sistema.
- **Limpeza robusta**: remoção de worktrees e pastas temporárias lida com arquivos somente leitura ou em uso, com novas tentativas.
- **Caminhos longos**: `core.longpaths` nas chamadas ao git feitas pelo Noctua e aplicativo habilitado para caminhos longos.
- **Chaves do DataProtection**: proteção com DPAPI e acesso da pasta `keys` restrito ao usuário no Windows.
- **Comandos dos passos**: validação do comportamento dos comandos liberados e dos bloqueios (`git push`, `gh pr`) no Claude Code do Windows, e checagem do Git Bash como requisito.
- **Comparação de caminhos e fuso horário**: comparação de caminhos coerente por sistema; fuso IANA e do Windows aceitos.
- **Interface**: exemplos de caminho por sistema (`C:\Users\voce\projetos\app` no Windows); o backend informa o sistema operacional no estado da instância.
- **Testes e entrega**: CLI falso multiplataforma, testes sem `/tmp` nem `/Users`, publicação `win-x64` e `win-arm64`, CI em matriz Windows, macOS e Linux, documentação e ADR.
- Nenhuma mudança que quebre o comportamento atual de macOS e Linux.

## Capabilities

### New Capabilities
- `windows-runtime-compat`: execução correta no Windows: localização dos executáveis, pastas sensíveis, comparação de caminhos, limpeza de arquivos, caminhos longos, proteção das chaves, comandos dos passos e fuso horário.
- `windows-autostart`: iniciar com o sistema no Windows por tarefa agendada, scripts PowerShell e detecção do registro.
- `windows-notifications`: alerta nativo (toast) do Windows para as notificações do Noctua.
- `frontend-os-awareness`: a interface mostra exemplos e textos de caminho conforme o sistema operacional da instância.
- `cross-platform-delivery`: testes multiplataforma, pacotes de publicação por sistema, CI em matriz e documentação.

### Modified Capabilities
(nenhuma: `openspec/specs/` ainda não tem specs principais)

## Impact

- Backend: `ClaudeProcess`/`ClaudeEnvironmentProbe`, `GitProcess`, `GhCliService`, `SensitivePathPolicy`, `NoctuaPaths`, DataProtection (`CrossCutting`), `ServiceRegistrationDetector`, `OsNotifiers`, `WorktreeManager`, `RunScratch`, estado da instância (campo de sistema operacional) e `Presentation` (manifesto e publicação).
- Frontend: `WorkspaceFormModal`, `PathRequestCard` e o contexto da instância.
- Scripts: novos `.ps1` em `scripts/windows/`; os `.sh` passam para `scripts/unix/` (mesmos nomes).
- Testes: `FakeClaude` e testes que usam caminhos fixos; novo workflow de CI.
- Docs: regra RN-L07, nova regra de suporte multiplataforma e novo ADR.
- Sem novas dependências obrigatórias para macOS e Linux; no Windows, Git for Windows passa a ser requisito para os passos com comandos.
