# automation-organization Specification

## Purpose

Define como o usuário organiza e encontra muitas automações com pastas e etiquetas gerenciadas, e como age em várias de uma vez. Estende `automations`.

## Requirements

### Requirement: Pastas hierárquicas
O sistema SHALL permitir criar, renomear, mover e excluir pastas com até 3 níveis, com nome único dentro da mesma pasta pai, e colocar cada automação em no máximo uma pasta (RN-A17).

#### Scenario: Nome repetido
- **WHEN** o usuário cria "Kerdos" numa pasta que já tem "Kerdos"
- **THEN** a criação é recusada com erro de negócio

#### Scenario: Profundidade
- **WHEN** o usuário tenta criar uma pasta no quarto nível
- **THEN** a criação é recusada informando o limite de 3 níveis

#### Scenario: Ciclo ao mover
- **WHEN** o usuário move uma pasta para dentro de uma das suas subpastas
- **THEN** a movimentação é recusada

### Requirement: Excluir pasta preserva automações
O sistema SHALL, ao excluir uma pasta, mover suas automações e subpastas para a pasta pai (ou raiz), pedindo confirmação com a contagem afetada, e nunca excluir automações (RN-A18, RN-A11).

#### Scenario: Pasta com automações
- **WHEN** o usuário exclui a pasta "Kerdos" com 4 automações dentro da pasta "Projetos"
- **THEN** as 4 automações passam para "Projetos" e a pasta deixa de existir

### Requirement: Etiquetas normalizadas
O sistema SHALL tratar etiquetas sem diferenciar maiúsculas e minúsculas nem espaços nas pontas, com até 30 caracteres, reaproveitando a existente ao digitar uma equivalente e oferecendo autocomplete com as já usadas (RN-A04, RN-A19).

#### Scenario: Grafia diferente
- **WHEN** existe a etiqueta "Kerdos" e o usuário digita " kerdos "
- **THEN** a automação recebe a etiqueta "Kerdos" existente, sem criar outra

### Requirement: Gestão de etiquetas
O sistema SHALL permitir listar etiquetas com a quantidade de automações, definir cor, renomear e mesclar uma etiqueta em outra, e a mesclagem SHALL aplicar a etiqueta de destino às automações afetadas sem duplicar (RN-A20).

#### Scenario: Mesclar
- **WHEN** o usuário mescla "financas" em "finanças"
- **THEN** as automações de "financas" passam a ter "finanças" e "financas" deixa de existir

### Requirement: Ações em lote
O sistema SHALL permitir, sobre uma seleção, uma pasta (com subpastas) ou uma etiqueta, ativar, pausar, mover de pasta e adicionar ou remover etiqueta, devolvendo o resultado por automação; falhas de uma não impedem as demais, e a ativação em lote respeita a validação de ativação (RN-A21, RN-A05, RN-A07).

#### Scenario: Ativação parcial
- **WHEN** o usuário ativa 5 automações de uma pasta e 1 tem espaço de trabalho inexistente
- **THEN** 4 são ativadas e o resultado lista a quinta com o motivo

#### Scenario: Pausar pasta
- **WHEN** o usuário pausa a pasta "Kerdos"
- **THEN** todas as automações ativas dela e das subpastas ficam pausadas, sem interromper execuções em andamento

### Requirement: Filtros por pasta e etiqueta
O sistema SHALL filtrar a lista de automações e o histórico de execuções por pasta (incluindo subpastas) e por etiqueta, e os filtros SHALL ser combináveis com os já existentes (RN-E10, RN-A22).

#### Scenario: Histórico por pasta
- **WHEN** o usuário filtra o histórico pela pasta "Kerdos" e estado "Falhou"
- **THEN** só execuções com falha de automações dessa pasta e subpastas são listadas

### Requirement: Pastas e etiquetas na exportação e importação
O sistema SHALL incluir no arquivo exportado a etiqueta por nome e a pasta como caminho relativo, e SHALL, ao importar, mostrar no resumo as pastas que serão criadas e reaproveitar as existentes pelo caminho (RN-A12, RN-A14).

#### Scenario: Importar com pasta nova
- **WHEN** o arquivo traz a pasta "Projetos/Kerdos" que não existe
- **THEN** o resumo informa que a pasta será criada e, ao confirmar, a automação entra nela como Rascunho
