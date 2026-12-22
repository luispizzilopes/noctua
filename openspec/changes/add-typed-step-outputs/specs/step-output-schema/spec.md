## Purpose

Define o contrato tipado de saída de uma etapa, como o retorno é validado e como o sistema garante, ao salvar, que quem consome uma saída a usa de forma compatível. Estende `step-execution` e `automation-flow`.

## ADDED Requirements

### Requirement: Tipos de campo de saída
O sistema SHALL permitir campos de saída dos tipos texto, número, booleano, enum, lista e objeto, com obrigatório ou opcional (padrão obrigatório), faixa para número, tamanho para texto e lista, e itens e campos internos para lista e objeto (RN-S13, RN-S30).

#### Scenario: Lista de objetos
- **WHEN** a etapa declara `features: lista de objeto {nome: texto, esforco: enum(P,M,G), link: texto opcional}`
- **THEN** o contrato aceita um retorno com uma lista de itens nesse formato

#### Scenario: Campos antigos
- **WHEN** uma automação existente declara `relevancia: 0–10` e `features: lista`
- **THEN** os campos continuam válidos como obrigatórios, sem alteração manual

### Requirement: Contrato completo enviado ao Claude
O sistema SHALL incluir na instrução final o contrato de retorno com todos os campos, tipos, restrições e um exemplo gerado do formato esperado (RN-S13, RN-S30).

#### Scenario: Enum
- **WHEN** o campo `esforco` é enum com P, M e G
- **THEN** a instrução lista os três valores permitidos

### Requirement: Validação com caminho do erro
O sistema SHALL validar o retorno contra o schema e, ao falhar, informar ao Claude cada violação com o caminho do campo e o motivo, em até 2 novas tentativas; persistindo, a etapa falha com "retorno inválido" listando as violações (RN-S31, RN-S13).

#### Scenario: Item inválido
- **WHEN** o terceiro item de `features` vem com `esforco = "XL"`
- **THEN** a violação informada é `features[2].esforco: valor fora de P, M, G`

#### Scenario: Campo obrigatório ausente
- **WHEN** o retorno não traz `relevancia`
- **THEN** a violação informada é `relevancia: campo obrigatório ausente`

#### Scenario: Campo opcional ausente
- **WHEN** o retorno não traz `link`, que é opcional
- **THEN** o retorno é aceito

### Requirement: Erro atribuído a quem produz
O sistema SHALL registrar a falha de retorno inválido na etapa que produziu o retorno, sem iniciar as etapas seguintes, e SHALL mostrar o JSON recebido e as violações no detalhe da etapa (RN-S32, RN-E09).

#### Scenario: Consumidor não executa
- **WHEN** a Pesquisa retorna fora do contrato e falha após as tentativas
- **THEN** o Plano não é iniciado e o erro aparece na Pesquisa

### Requirement: Validação do consumidor ao salvar e ativar
O sistema SHALL verificar, ao salvar e ao ativar, que cada referência `{etapas.<chave>.<campo>}`, cada condição por campo e cada "repetir para cada item" apontam para campos declarados na etapa de origem e com tipo compatível com o uso (RN-S33, RN-A05).

#### Scenario: Campo inexistente
- **WHEN** a instrução do Plano usa `{etapas.pesquisa.prioridade}` e a Pesquisa não declara `prioridade`
- **THEN** a ativação é recusada com a etapa, a referência e os campos disponíveis

#### Scenario: Operador incompatível
- **WHEN** a condição usa `≥ 7` sobre um campo de texto
- **THEN** o salvamento é recusado informando que o operador só vale para número

#### Scenario: Repetição sobre campo que não é lista
- **WHEN** "repetir para cada item" aponta para um campo número
- **THEN** o salvamento é recusado informando que a origem precisa ser uma lista

### Requirement: Alteração de contrato com consumidores
O sistema SHALL, ao remover ou mudar o tipo de um campo usado por etapas seguintes, recusar o salvamento listando os consumidores afetados (RN-S34).

#### Scenario: Remover campo em uso
- **WHEN** o usuário remove `relevancia` e uma condição da Pesquisa a usa
- **THEN** o salvamento é recusado listando a condição afetada
