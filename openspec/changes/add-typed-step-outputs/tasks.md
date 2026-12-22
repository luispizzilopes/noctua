## 1. Domínio

- [ ] 1.1 `OutputField`/`OutputSchema` com tipos, obrigatório, restrições, limite de profundidade (3) e de campos (30); verificar com testes de construção válida e inválida
- [ ] 1.2 `OutputSchema.Validate` com `Violation` e caminho (`a.b[2].c`); verificar com testes por tipo, enum, opcional, faixa e item de lista
- [ ] 1.3 Leitura dos campos simples antigos como campos obrigatórios; verificar com fixtures de automações existentes
- [ ] 1.4 `OperatorTypeMatrix` e `ContractChecker` (referências, condições, fonte de repetição, remoção ou troca de tipo); verificar com testes por tabela e o exemplo "Novas features do Kerdos"

## 2. Aplicação

- [ ] 2.1 `OutputContractWriter` com descrição e exemplo na instrução final; verificar o texto gerado com enum, lista de objetos e opcional
- [ ] 2.2 Validação do retorno na execução com até 2 novas tentativas informando as violações; verificar com fixtures de stream-json válida, com item inválido e com campo ausente
- [ ] 2.3 Registrar JSON recebido e violações na etapa produtora e impedir o início da seguinte; verificar que o consumidor não roda
- [ ] 2.4 Integrar o `ContractChecker` ao `CommandValidator` da automação e à ativação; verificar erro por campo (etapa, referência e campos disponíveis)
- [ ] 2.5 Reaproveitar `OperatorTypeMatrix` no `FieldConditionEvaluator`; verificar que salvar e executar aceitam e recusam os mesmos casos

## 3. Persistência

- [ ] 3.1 Migration `AddOutputSchemaVersion`; verificar em SQLite real com versões antigas e novas na mesma base

## 4. Frontend

- [ ] 4.1 Editor de campos de retorno com tipos aninhados, enum, opcional e restrições; verificar criação de lista de objetos
- [ ] 4.2 Erros de contrato no editor de fluxo, ligados à etapa e à referência; verificar com `extractApiError`
- [ ] 4.3 Detalhe da etapa com JSON recebido e violações; verificar com retorno inválido

## 5. Documentação e ponta a ponta

- [ ] 5.1 Ampliar RN-S13 e registrar RN-S30 a RN-S34 em `Etapas e cascata.md`, e a decisão no `Registro de decisões`
- [ ] 5.2 Teste ponta a ponta com CLI falso: Pesquisa com lista de objetos → repetir por item; verificar a falha na produtora quando o retorno sai do contrato
