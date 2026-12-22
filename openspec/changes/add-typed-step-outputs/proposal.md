## Why

Hoje uma etapa pode declarar campos de retorno simples (`features: lista`, `relevancia: 0–10`) e o sistema valida tipo e faixa (RN-S13). Isso não cobre listas de objetos (`features: [{nome, esforço, link}]`), valores de um conjunto fixo, campos opcionais nem a checagem do lado de quem consome: uma referência `{etapas.pesquisa.relevancia}` errada só falha em tempo de execução, depois de gastar uso da assinatura. Um contrato mais rico e verificado ao salvar deixa a cascata mais previsível.

## What Changes

- Modelo de campos de saída expandido: texto, número, booleano, **enum**, **lista** de qualquer tipo e **objeto** aninhado, com `obrigatório`, faixa, tamanho e itens.
- O contrato enviado ao Claude passa a incluir o schema completo, e a validação aponta o caminho do problema (`features[2].esforco`).
- Erro de retorno inválido é atribuído à etapa que **produziu** o retorno, com o caminho do campo e o motivo, em vez de falhar na etapa que consome.
- **Validação do consumidor ao salvar e ativar**: referências `{etapas.<chave>.<campo>}`, condições por campo e "repetir para cada item" precisam apontar para campos declarados e de tipo compatível (ex.: `≥` só em número; repetição só em lista).
- Campos simples já existentes continuam válidos (são um subconjunto do novo modelo, obrigatórios por padrão).

## Capabilities

### New Capabilities
- `step-output-schema`: modelo de campos tipados de uma etapa, validação do retorno com caminho do erro e checagem do contrato entre quem produz e quem consome.

### Modified Capabilities
(nenhuma; estende `step-execution` e `automation-flow`, ainda não arquivados, por isso os requisitos entram como `ADDED`)

## Impact

- Regras: amplia RN-S13 e acrescenta RN-S30 a RN-S34 em `docs/02 - Regras de negócio/Etapas e cascata.md`.
- Domain: value objects `OutputField` (árvore de tipos) e `OutputSchema`; serviço de domínio `ContractChecker`.
- Application: validador de retorno com caminho de erro; integração no `CommandValidator` da automação e na ativação (RN-A05).
- Frontend: editor de campos de retorno com tipos aninhados; erros de contrato no editor de fluxo.
- Depende de `add-step-execution`, `add-automation-authoring`, `add-cascade-flow` e `add-frontend`.

## Premissas

- Sem dependência externa nova: o schema é um modelo próprio e restrito (não JSON Schema completo), e o contrato enviado ao Claude é gerado a partir dele.
- A sugestão automática de schema pelo assistente de automações fica fora desta mudança.
