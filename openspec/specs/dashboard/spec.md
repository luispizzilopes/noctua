# dashboard Specification

## Purpose
Reúne numa única consulta o que o usuário precisa ver ao abrir o Noctua: o que rodou, o que espera por ele, o que vem a seguir e se a instância está saudável.

## Requirements

### Requirement: Visão geral da instância
O sistema SHALL devolver numa consulta: execuções das últimas 24 h por estado, aprovações pendentes com prazo, falhas recentes, próximas 5 execuções previstas entre todas as automações ativas, execuções rodando e na fila, pausa global por limite de uso (se houver) e status do Claude Code.

#### Scenario: Abrir o Noctua pela manhã
- **WHEN** o usuário abre o painel às 08:00 depois de execuções na madrugada
- **THEN** vê quantas execuções concluíram e falharam nas últimas 24 h, as aprovações pendentes e as próximas execuções

#### Scenario: Fila pausada
- **WHEN** a fila está pausada por limite de uso até 15:00
- **THEN** o painel informa a pausa e o horário de liberação
