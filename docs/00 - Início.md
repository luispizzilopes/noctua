---
tags: [noctua, moc]
atualizado: 2026-12-20
---
# 🦉 Noctua

Orquestrador local e open source de automações com o **Claude Code**. Cada pessoa roda a própria instância (`127.0.0.1:15000`), com a própria conta, e recebe o resultado de cada execução como tarefas em um Kanban ou TODO list.

> Documento colaborativo original: [Regras de negócio — Noctua](https://claude.ai/artifact/6ZK8qibZAU3vtWMVYSS7zd)

## Visão
- [[Visão geral e princípios]]
- [[Viabilidade e uso da assinatura]]
- [[Ideias técnicas iniciais]] *(histórico — substituído pela arquitetura abaixo)*

## Regras de negócio
1. [[Glossário]]
2. [[Automações]]
3. [[Gatilhos e agendamentos]]
4. [[Etapas e cascata]]
5. [[Modelos de LLM]]
6. [[Permissões e segurança]]
7. [[Execuções e retorno]]
8. [[Kanban e TODO]]
9. [[Notificações]]
10. [[Assistente de automações]]
11. [[Limites e concorrência]]
12. [[E-mail]]
13. [[Plataformas]]
14. [[Etapas HTTP]]

## Exemplos
- [[Exemplo - Novas features do Kerdos]]
- [[Exemplo - Atualizar planilha de cotações]]

## Arquitetura
- [[MOC Arquitetura]] — visão geral, camadas, motor de execução, integração com Claude Code
- Estrutura de pastas: [[Monorepo]] · [[Backend]] · [[Frontend]]
- [[MOC Princípios]] — Clean Architecture, CQRS, DDD, design patterns, SOLID, convenções, testes

## Decisões
- [[Registro de decisões]] — decisões de produto
- [[MOC Decisões]] — ADRs de arquitetura
- [[Fora de escopo]]

## Protótipo
- [[Protótipo visual]] — `prototipo/index.html`

## Convenção de IDs das regras
| Prefixo | Área |
| --- | --- |
| RN-A | [[Automações]] |
| RN-G | [[Gatilhos e agendamentos]] |
| RN-S | [[Etapas e cascata]] |
| RN-M | [[Modelos de LLM]] |
| RN-P | [[Permissões e segurança]] |
| RN-E | [[Execuções e retorno]] |
| RN-K | [[Kanban e TODO]] |
| RN-N | [[Notificações]] |
| RN-I | [[Assistente de automações]] |
| RN-L | [[Limites e concorrência]] |
| RN-D | [[E-mail]] |
| RN-H | [[Etapas HTTP]] |
| RN-O | [[Plataformas]] |
