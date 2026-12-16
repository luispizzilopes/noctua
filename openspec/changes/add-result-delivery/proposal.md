## Why

"Toda execução gera retorno visível" (princípio 4). As execuções já produzem resultados, mas eles ainda não chegam ao Kanban ou à TODO list do usuário. Esta mudança monta o resultado final e o entrega como tarefas no destino, no modo escolhido, movendo cartões conforme o estado, evitando duplicatas e permitindo agir a partir da tarefa (RN-E02, RN-E03, RN-K03, RN-K05 a RN-K11).

## What Changes

- Montagem do **resultado final** da execução: estado, resumo de cada etapa, artefatos, duração, modelos usados, consumo, ações bloqueadas e itens não processados (RN-E02).
- `ITaskDestination` (Kanban e TODO) e `ITaskCreationStrategy` por modo: uma por execução (padrão, atualizada conforme as etapas avançam), uma por etapa, uma por item encontrado, só em exceções (RN-K03 a RN-K06).
- Destino padrão da automação com sobrescrita por etapa (RN-K03).
- Regras: execuções Puladas não geram tarefa; "Concluída sem ação" só com a opção ligada (RN-K05); aprovações pendentes sempre geram tarefa com ações de aprovar e rejeitar (RN-K06).
- Coluna de entrada por estado e movimento automático do cartão até o usuário mexer nele (RN-K08, RN-K09).
- Deduplicação por PR, URL ou título normalizado contra tarefas não concluídas da mesma automação, com anotação de recorrência (RN-K10).
- Ações a partir da tarefa: abrir execução, reexecutar, aprovar/rejeitar e disparar outra automação usando a tarefa como entrada (RN-K11).

## Capabilities

### New Capabilities
- `result-delivery`: montagem do resultado final e sua entrega como tarefas nos destinos, incluindo modos, colunas por estado, deduplicação e ações a partir da tarefa.

### Modified Capabilities
(nenhuma)

## Impact

- Application: `Services/Execution/Destinations/*`, `Services/Execution/TaskModes/*`, EventHandlers de `RunStateChanged`, `StepCompleted`, `ApprovalRequested`, `RunFinished`.
- Domain: `RunResult` (VO), campo `ItemSourceField` na configuração da automação, vínculo `Card/TodoItem ↔ Run` com chave de deduplicação.
- API: `POST /tasks/{kind}/{id}/trigger-automation`; `GET /runs/{id}/result`.
- Depende de `add-cascade-flow` e `add-boards-and-todo-lists`.
