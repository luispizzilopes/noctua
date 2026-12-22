## Context

`add-step-execution` valida campos simples de retorno e faz até 2 novas tentativas informando o erro. `add-automation-authoring` valida o fluxo ao salvar (ciclos, referências básicas). `add-cascade-flow` avalia condições por campo e repete por item. Faltava uma única fonte de verdade para o formato de cada campo.

## Goals / Non-Goals

**Goals:** modelo de tipos único para produzir, validar e consumir; erro com caminho; contrato verificado antes de gastar uso.

**Non-Goals:** suportar JSON Schema completo (`oneOf`, `$ref`), sugestão automática de schema, validação semântica do conteúdo (só formato).

## Decisions

- **Modelo próprio `OutputField`** como árvore (`Text`, `Number`, `Boolean`, `Enum`, `List<T>`, `Object{fields}`) com `Required` e restrições por tipo. Alternativa descartada: biblioteca de JSON Schema, por trazer superfície grande, ambiguidades e dependência nova para um subconjunto pequeno.
- **Compatibilidade**: o formato atual de campos simples é lido como `OutputField` obrigatório do tipo correspondente; nenhuma migração destrutiva, só mapeamento ao carregar (Migration `AddOutputSchemaVersion` marca a versão do formato).
- **`OutputSchema.Validate(JsonElement)`** devolve `ErrorOr<Success>` com lista de `Violation { Path, Message }`, percorrendo a árvore sem lançar exceção. Os caminhos usam a notação `a.b[2].c`.
- **Contrato textual**: um `OutputContractWriter` gera, a partir do schema, a descrição e um exemplo de JSON para a instrução final, no lugar do texto atual de campos simples.
- **`ContractChecker` (serviço de domínio puro)** recebe a definição do fluxo e devolve as violações de contrato: referências `{etapas.x.campo}` na instrução, condições por campo, fonte de repetição e saídas removidas ou alteradas. Roda no `CommandValidator` ao salvar e no validador de ativação (RN-A05); sem I/O, testável por tabela.
- **Compatibilidade de operadores** definida em uma tabela única `OperatorTypeMatrix`, reutilizada pelo `FieldConditionEvaluator` de `add-cascade-flow`, para validar ao salvar com a mesma regra usada ao executar.
- **Atribuição do erro**: o retorno inválido continua sendo falha do `StepRun` produtor; o detalhe guarda o JSON recebido (com segredos mascarados) e as violações.

## Risks / Trade-offs

- [Schemas grandes aumentam o texto da instrução e o uso] → exemplo gerado enxuto e limite de profundidade (3 níveis) e de campos (30 por etapa).
- [Claude devolve JSON válido com conteúdo vazio para satisfazer o schema] → fora de escopo; só o formato é validado.
- [Mudança de tipo em automação ativa quebra consumidores] → recusa ao salvar listando consumidores (RN-S34).

## Migration Plan

Migration `AddOutputSchemaVersion` acrescenta a versão do formato de schema na definição da etapa; versões antigas são lidas como campos simples obrigatórios.
