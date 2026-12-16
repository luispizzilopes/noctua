---
tipo: principio
tags: [noctua, principios, testes]
---
# Testes

| Nível | Pasta | O que cobre |
| --- | --- | --- |
| Domain | `Tests/Domain` | Transições do `Run`, ativação da `Automation`, `NextStepResolver`, `ScheduleCalculator` (fuso, horário de verão), `FlowGraphValidator` |
| Application | `Tests/Application` | Behaviors, passos do pipeline, estratégias de condição e destino |
| Infrastructure | `Tests/Infrastructure` | `ClaudeCodeCliRunner` com **CLI falso** (fixtures de stream-json), `GitCliService` em repo temporário |
| Integration | `Tests/Integration` | TestServer + SQLite real em arquivo temporário; fluxo completo Pesquisa → Plano → PR com CLI falso |
| Frontend | `noctua-frontend` (vitest) | Hooks e componentes críticos (editor de fluxo, Kanban) |

- `TestFactories` para montar agregados (como no Kerdos).
- Nunca mockar o banco em integração; nunca chamar o Claude real em testes.
- `IClock` falso para testar agendamentos e expirações.
