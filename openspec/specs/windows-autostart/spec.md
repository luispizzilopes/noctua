# windows-autostart Specification

## Purpose
Permite que a instância do Noctua inicie com o Windows e reinicie se cair, como já ocorre no macOS e no Linux (RN-L07).

## Requirements

### Requirement: Instalar para iniciar com o sistema
O sistema SHALL oferecer um script PowerShell que registra o Noctua como tarefa agendada ao fazer logon, executada com o usuário que instalou (para usar o `claude` autenticado dele), reiniciando se cair, sem exigir privilégios de administrador, e SHALL oferecer opções de pasta da publicação, pasta de dados, não iniciar agora e simulação (`-DryRun`).

#### Scenario: Instalação
- **WHEN** o usuário roda o script de instalação com a publicação em `dist\noctua`
- **THEN** a tarefa agendada é criada para o usuário atual e a instância inicia

#### Scenario: Simulação
- **WHEN** o script é executado com `-DryRun`
- **THEN** mostra o que seria criado e não altera o sistema

#### Scenario: Reinstalação
- **WHEN** a tarefa já existe
- **THEN** ela é atualizada sem duplicar

### Requirement: Remover o registro
O sistema SHALL oferecer um script PowerShell que remove a tarefa agendada sem apagar os dados da instância.

#### Scenario: Remoção
- **WHEN** o usuário roda o script de remoção
- **THEN** a tarefa deixa de existir e `~\.noctua` permanece

### Requirement: Detecção do registro
O sistema SHALL detectar no Windows se a instância está registrada para iniciar com o sistema e SHALL informar o mecanismo ("tarefa agendada") no estado da instância, para que alertas e a tela de configurações usem a mesma regra dos outros sistemas.

#### Scenario: Registrada
- **WHEN** a tarefa agendada existe e está habilitada
- **THEN** o estado informa que a instância inicia com o sistema

#### Scenario: Não registrada
- **WHEN** a tarefa não existe
- **THEN** o estado informa que não inicia com o sistema e o alerta de horários perdidos continua valendo

### Requirement: Scripts de desenvolvimento e build
O sistema SHALL oferecer scripts PowerShell equivalentes a `dev.sh` e `build.sh`, que subem o ambiente de desenvolvimento e geram o pacote de um único processo (backend publicado com o frontend em `wwwroot`).

#### Scenario: Build
- **WHEN** o usuário roda o script de build no Windows
- **THEN** `dist\noctua` contém o backend publicado e o frontend em `wwwroot`
