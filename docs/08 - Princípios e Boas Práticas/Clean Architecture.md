---
tipo: principio
tags: [noctua, principios, clean-architecture]
---
# Clean Architecture

- Dependências **sempre para dentro**: Presentation/BackgroundJobs → Application → Domain ← Infrastructure.
- O Domain não conhece EF Core, processos, SignalR nem arquivos. Ele declara **interfaces** (`IClaudeCodeRunner`, `IGitService`, `IRunLogStore`…) e a Infrastructure implementa.
- A Application não conhece HTTP nem SignalR; avisa a interface por `IRealtimeNotifier` (implementado na Presentation).
- Jobs são outra **porta de entrada**, como os controllers: só traduzem tempo em commands.
- Trocar o `claude` CLI por outro executor no futuro (RN-M08) = nova implementação de `IClaudeCodeRunner`, sem mexer em domínio nem casos de uso.

Ver [[Backend - Camadas]], [[ADR-01 Clean Architecture com DDD e CQRS]].
