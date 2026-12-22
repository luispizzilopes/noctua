# instance-availability Specification

## Purpose
Ajuda o usuário a manter a instância rodando nos horários das automações, já que o Noctua só executa enquanto está ativo na máquina (RN-L07).

## Requirements

### Requirement: Iniciar com o sistema operacional
O sistema SHALL oferecer scripts para registrar e remover a instância como serviço do usuário que inicia com o sistema operacional (launchd no macOS e systemd de usuário no Linux), usando a mesma pasta de dados (RN-L07).

#### Scenario: Instalação no macOS
- **WHEN** o usuário roda o script de instalação no macOS
- **THEN** a instância passa a iniciar no login do usuário e reiniciar se cair

### Requirement: Status de disponibilidade
O sistema SHALL informar no status da instância se ela está registrada para iniciar com o sistema e SHALL alertar quando houver automação ativa e a instância não estiver registrada.

#### Scenario: Sem serviço
- **WHEN** existe automação ativa e a instância não está registrada como serviço
- **THEN** o status traz o alerta "as automações só rodam enquanto o Noctua estiver aberto"
