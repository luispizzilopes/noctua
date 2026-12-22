# frontend-os-awareness Specification

## Purpose
Mostra na interface exemplos e orientações de caminho adequados ao sistema operacional da instância.

## Requirements

### Requirement: Sistema operacional da instância
O sistema SHALL informar o sistema operacional (`windows`, `macos` ou `linux`) no estado da instância.

#### Scenario: Estado da instância
- **WHEN** a interface consulta o estado da instância
- **THEN** a resposta inclui o sistema operacional

### Requirement: Exemplos de caminho por sistema
A interface SHALL mostrar exemplos de caminho no formato do sistema da instância (`C:\Users\voce\projetos\app` no Windows, `/Users/voce/projetos/app` no macOS, `/home/voce/projetos/app` no Linux) nos campos de espaço de trabalho e de pedido de caminho do assistente.

#### Scenario: Instância no Windows
- **WHEN** a instância roda no Windows e o usuário abre o cadastro de espaço de trabalho
- **THEN** o exemplo do campo é um caminho no formato do Windows

#### Scenario: Estado ainda não carregado
- **WHEN** o estado da instância ainda não chegou
- **THEN** a interface mostra um exemplo neutro e não quebra
