---
tipo: adr
numero: 7
status: aceita
tags: [adr]
---
# ADR-07 — SignalR para tempo real

> [!info] Status: aceita

## Contexto
Log ao vivo, estados de execução, cartões e notificações precisam aparecer sem recarregar.

## Decisão
Hub SignalR só de saída em `/hubs/noctua`, alimentado por `IRealtimeNotifier`.

## Consequências
- Nativo do ASP.NET Core, cliente oficial `@microsoft/signalr`.
- Ações do usuário continuam pela API REST.
