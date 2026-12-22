# windows-notifications Specification

## Purpose
Entrega no Windows os alertas nativos das notificações do Noctua, como já ocorre no macOS e no Linux.

## Requirements

### Requirement: Alerta nativo no Windows
O sistema SHALL exibir um alerta nativo do Windows (toast) para as notificações que hoje geram alerta no macOS e no Linux, respeitando horário de silêncio e as preferências da pessoa, e SHALL tratar texto com aspas, quebras de linha e caracteres especiais sem interpretá-lo como comando.

#### Scenario: Notificação com alerta
- **WHEN** uma notificação elegível a alerta é criada no Windows
- **THEN** um toast com título e mensagem aparece

#### Scenario: Texto com caracteres especiais
- **WHEN** o título contém aspas, `$(...)` ou quebras de linha
- **THEN** o toast mostra o texto literal e nada é executado

#### Scenario: Falha do alerta
- **WHEN** o sistema não consegue exibir o toast
- **THEN** a notificação continua registrada no Noctua e a falha é só logada
