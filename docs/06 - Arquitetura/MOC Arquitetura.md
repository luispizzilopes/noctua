---
tipo: moc
tags: [noctua, arquitetura]
---
# Arquitetura

O Noctua é um **monorepo** com backend .NET e frontend React, seguindo os mesmos padrões do Kerdos: Clean Architecture + DDD + CQRS no backend e camadas horizontais (página → hook → service → api) no frontend.

- [[Visão geral da arquitetura]] — processo único local, componentes e como conversam
- [[Backend - Camadas]] — projetos da solução e regra de dependência
- [[Backend - Fluxo de uma Requisição]] — do HTTP até o UseCase
- [[Motor de Execução]] — scheduler, fila, runner e máquina de estados da execução
- [[Integração com Claude Code]] — como o CLI é chamado, permissões e parsing do stream
- [[Tempo Real]] — SignalR para logs ao vivo, estados e notificações
- [[Persistência]] — SQLite local, logs em arquivo, pasta de dados
- [[Segurança da Instância Local]] — bind em 127.0.0.1, token local, Host guard, segredos
- [[Tratamento de Erros]] — ErrorOr do domínio até o HTTP
- [[Frontend - Arquitetura]] — camadas, contexts, tempo real

Estrutura de pastas: [[Monorepo]], [[Backend]], [[Frontend]].
Princípios: [[MOC Princípios]]. Decisões: [[MOC Decisões]].
