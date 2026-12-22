# windows-runtime-compat Specification

## Purpose
Faz o Noctua executar no Windows com as mesmas garantias de segurança e confiabilidade de macOS e Linux.

## Requirements

### Requirement: Localização dos executáveis externos
O sistema SHALL localizar `claude`, `git` e `gh` pelo caminho configurado ou, na falta, pelo `PATH`, aceitando no Windows as extensões `.exe` e `.cmd`, e SHALL informar de forma clara qual executável não foi encontrado e como instalá-lo.

#### Scenario: Claude instalado por npm no Windows
- **WHEN** o `claude` existe só como `claude.cmd` no `PATH`
- **THEN** o estado do Claude Code fica pronto e as execuções o usam normalmente

#### Scenario: Executável ausente
- **WHEN** o `git` não está instalado
- **THEN** a operação que o exige falha com uma mensagem em português dizendo que o git não foi encontrado, sem exceção não tratada

#### Scenario: Caminho configurado
- **WHEN** o caminho do `claude` está configurado explicitamente
- **THEN** esse caminho é usado antes de qualquer busca no `PATH`

### Requirement: Pastas sensíveis do Windows
O sistema SHALL recusar como espaço de trabalho, com tudo que há dentro, as pastas do sistema do Windows (`C:\Windows`, `Program Files`, `Program Files (x86)`, `ProgramData`) e as pastas de credenciais do usuário em `%APPDATA%` e `%LOCALAPPDATA%`, além das já protegidas no home, e SHALL comparar caminhos sem diferenciar maiúsculas e minúsculas no Windows.

#### Scenario: Pasta do sistema
- **WHEN** o usuário informa `C:\Windows\System32` como espaço de trabalho
- **THEN** o cadastro é recusado dizendo que é uma pasta do sistema

#### Scenario: Credenciais do GitHub CLI
- **WHEN** o usuário informa `%APPDATA%\GitHub CLI`
- **THEN** o cadastro é recusado dizendo que guarda chaves ou credenciais

#### Scenario: Maiúsculas diferentes
- **WHEN** o caminho informado difere do protegido só pelas maiúsculas
- **THEN** o cadastro é recusado do mesmo jeito

### Requirement: Limpeza de arquivos temporários e worktrees
O sistema SHALL remover pastas temporárias e worktrees mesmo com arquivos somente leitura ou momentaneamente em uso, tentando de novo por um tempo limitado, e SHALL registrar no log, sem falhar a execução, o que não puder ser removido.

#### Scenario: Arquivos somente leitura
- **WHEN** a worktree contém objetos do `.git` somente leitura
- **THEN** a worktree é removida por completo

#### Scenario: Arquivo em uso
- **WHEN** um arquivo está aberto por outro processo durante a limpeza
- **THEN** o sistema tenta de novo e, se persistir, registra o aviso e segue

### Requirement: Caminhos longos
O sistema SHALL operar sobre worktrees e pastas com caminhos acima de 260 caracteres no Windows, habilitando caminhos longos nas chamadas ao git e no próprio aplicativo.

#### Scenario: Repositório com pastas profundas
- **WHEN** uma worktree contém um caminho de mais de 260 caracteres
- **THEN** criar, usar e remover a worktree funcionam

### Requirement: Proteção das chaves de segredos
O sistema SHALL proteger as chaves que decifram os segredos do cofre de modo que apenas o usuário dono da instância consiga lê-las, em todos os sistemas: no Windows, com a proteção do próprio sistema (DPAPI) e acesso da pasta restrito ao usuário.

#### Scenario: Chaves em disco no Windows
- **WHEN** a instância cria suas chaves no Windows
- **THEN** o arquivo de chave não está em texto aberto e a pasta só é acessível ao usuário

#### Scenario: Comportamento nos demais sistemas
- **WHEN** a instância roda no macOS ou no Linux
- **THEN** a pasta de chaves continua com acesso restrito ao dono, como antes

### Requirement: Comandos dos passos no Windows
O sistema SHALL aplicar as regras de comandos liberados e de bloqueio (`git push`, `gh pr`) também no Windows e SHALL informar, no estado do Claude Code, quando falta o Git for Windows exigido para executar comandos nos passos.

#### Scenario: Comando liberado
- **WHEN** um passo libera `git branch` e roda no Windows
- **THEN** o comando é executado e o resultado volta ao passo

#### Scenario: Comando bloqueado
- **WHEN** o Claude tenta `git push` num passo no Windows
- **THEN** o comando é negado e registrado como ação bloqueada

#### Scenario: Git for Windows ausente
- **WHEN** o Git for Windows não está instalado
- **THEN** o estado do Claude Code avisa e a ativação de automações com comandos fica impedida com mensagem clara

### Requirement: Fuso horário
O sistema SHALL aceitar identificadores de fuso IANA e do Windows e SHALL calcular horários de gatilhos corretamente em ambos.

#### Scenario: Fuso IANA no Windows
- **WHEN** a instância tem o fuso `America/Sao_Paulo` e roda no Windows
- **THEN** um gatilho às 09:00 dispara às 09:00 de Brasília
