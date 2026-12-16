---
tipo: principio
tags: [noctua, principios, solid]
---
# SOLID no Noctua

| Princípio | Como aplicado |
| --- | --- |
| **S** | Command, Handler, Validator, UseCase, Repository e cada passo do pipeline são tipos distintos |
| **O** | Tipos de ação, gatilho, condição, destino e modo de tarefa entram por Strategy, sem alterar código existente |
| **L** | Qualquer `IClaudeCodeRunner` (real ou falso) e `ITaskDestination` (Kanban ou TODO) é intercambiável |
| **I** | Interfaces pequenas: `IRunLogStore`, `IWorkspaceLock`, `ISecretProtector`, `IRealtimeNotifier` |
| **D** | Domain e Application dependem de abstrações; Infrastructure e Presentation implementam e o CrossCutting registra |
