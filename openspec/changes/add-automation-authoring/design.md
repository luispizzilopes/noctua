## Context

Os cadastros de apoio (espaços, segredos, perfis, destinos) já existem com verificadores de uso nulos. O editor de fluxo do frontend (`@xyflow/react`) edita o grafo inteiro e salva de uma vez. Ver `docs/02 - Regras de negócio/Automações.md`, `Etapas e cascata.md` e `docs/07 - Estrutura de Pastas/Backend.md` (módulo Automation).

## Goals / Non-Goals

**Goals:** modelo de domínio completo e estável da definição, validação de grafo e gatilhos, versionamento imutável.

**Non-Goals:** calcular próximas ocorrências e disparar gatilhos (`add-trigger-scheduling`); executar etapas, avaliar condições e aprovar (`add-run-engine`, `add-step-execution`, `add-cascade-flow`); cancelar execução em andamento ao pausar (RN-A07, em `add-run-engine`); exportar/importar (`add-automation-import-export`); preferências de notificação por automação (`add-notifications`).

## Decisions

- **Agregado único `Automation`** contendo `Step`, `StepLink`, `Trigger` e `Variable` como entidades/VOs internas. A definição é pequena (dezenas de etapas no máximo) e toda regra de grafo precisa da visão completa. Alternativa (etapas como agregados próprios) quebraria invariantes de grafo entre transações.
- **API de documento inteiro**: `PUT /api/v1/automations/{id}` recebe a definição completa (etapas, ligações, gatilhos). O UseCase faz diff com o estado atual e aplica. Erros de validação voltam todos de uma vez (lista de problemas com caminho, ex. `steps[2].links[0].condition`). Alternativa (endpoints granulares por etapa) multiplicaria versões a cada clique.
- **Identidade estável de etapas**: `StepId` (GUID) + `Key` legível. Ligações referenciam `StepId`, instruções referenciam `Key`. Renomear a chave atualiza referências `{etapas.<chave>...}` nas instruções automaticamente.
- **`FlowGraphValidator` (serviço de domínio)**: uma etapa inicial (grau de entrada zero), alcançabilidade por BFS, ciclo por DFS com cores, "caso contrário" único e último, campos usados em condições existem na etapa de origem, blocos de repetição bem aninhados (o fim do bloco é alcançável a partir do início sem sair dele).
- **`ChainCycleDetector`**: grafo entre automações a partir dos gatilhos encadeados de todas as automações não arquivadas; DFS ao salvar.
- **`ActionTypeCatalog` (Strategy `IActionTypeStrategy` por tipo)** no Domain: permissões padrão, retorno padrão, tempo máximo padrão, exigência de repositório. A Application só consulta.
- **Condição como VO polimórfico**: `StatusCondition`, `FieldCondition(campo, operador, valor)`, `NaturalLanguageCondition(pergunta)`, `Otherwise`. Avaliação fica em `add-cascade-flow`.
- **Versionamento (Memento)**: `AutomationVersion { Number, CreatedAt, SnapshotJson }` serializado com `System.Text.Json` e schema versionado (`snapshotSchema: 1`). A automação guarda `CurrentVersion` e `EverActivated`. Diferenças calculadas comparando os snapshots por identidade estável (StepId, TriggerId). Restaurar = aplicar snapshot como nova edição.
- **Validação de ativação** em `Automation.Activate(ActivationContext)`: o UseCase monta o contexto (espaços disponíveis, segredos existentes, status do Claude, último teste de modelos, destinos e colunas) e o agregado decide; devolve todos os erros acumulados (`List<Error>`).
- **Exclusão**: soft delete (`DeletedAt`, `DeletedName`) quando o histórico é mantido; exclusão física em cascata das execuções e tarefas vinculadas quando não. Impedida com execução não final (verificado via `IRunRepository` quando existir; até lá, sempre permitido).
- **Modelos prontos** como JSON embutido no assembly da Application, desserializados no mesmo formato do snapshot.
- **Verificadores de uso**: implementações reais consultando a tabela de etapas/automações não excluídas e não arquivadas, substituindo as nulas.

## Risks / Trade-offs

- [Snapshot JSON pode divergir do modelo de domínio em versões futuras] → `snapshotSchema` + migrador de snapshots na leitura.
- [Documento inteiro grande em uma requisição] → limite de 1 MB e no máximo 50 etapas por automação (constante em `Defaults`).
- [Condições em linguagem natural custam uso] → só documentado aqui; o custo aparece em `add-cascade-flow`.

## Migration Plan

Migration `AddAutomations` cria `Automations`, `Steps`, `StepLinks`, `Triggers`, `AutomationVersions`, `AutomationTags`. Os verificadores nulos são substituídos no registro de DI.
