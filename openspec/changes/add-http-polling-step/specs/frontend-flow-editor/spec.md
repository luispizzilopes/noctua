## ADDED Requirements

### Requirement: Etapa de polling no editor de fluxo
A interface SHALL oferecer o tipo HTTP com polling no editor de fluxo, reutilizando o editor de requisição da etapa HTTP para a requisição inicial (opcional) e a de consulta, e SHALL mostrar os campos de condição de sucesso e de falha, intervalo, backoff, prazo, máximo de consultas, falhas consecutivas e ação ao vencer, com ajuda sobre os valores padrão e o mínimo (RN-H16 a RN-H22).

#### Scenario: Escolher o tipo
- **WHEN** o usuário escolhe HTTP com polling
- **THEN** o painel mostra as duas requisições, as condições e os limites, e não mostra modelo, espaço de trabalho nem permissões

#### Scenario: Marcador da requisição inicial
- **WHEN** o usuário digita `{requisicao.` na consulta
- **THEN** o editor sugere os campos da requisição inicial e avisa se ela não estiver definida

#### Scenario: Prazo total em repetição
- **WHEN** a etapa de polling está dentro de uma repetição por item
- **THEN** o editor mostra o prazo total máximo (itens × prazo)

#### Scenario: Erro de intervalo
- **WHEN** a API recusa um intervalo abaixo do mínimo
- **THEN** o editor mostra o erro no campo, usando `extractApiError`
