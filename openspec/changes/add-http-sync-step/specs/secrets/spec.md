## ADDED Requirements

### Requirement: Segredos na etapa HTTP
O sistema SHALL resolver `{segredos.NOME}` nos headers, query params e body da etapa HTTP somente no momento do envio e SHALL aplicar o mascaramento a toda representação gravada da requisição e da resposta, inclusive URL, headers, corpo e mensagens de erro (RN-H04, RN-P10).

#### Scenario: Erro de conexão com a URL
- **WHEN** a requisição falha e a mensagem de erro contém a URL com o valor de um segredo em um query param
- **THEN** a mensagem gravada e exibida mostra `••••` no lugar do valor

#### Scenario: Exclusão de segredo referenciado
- **WHEN** o usuário exclui um segredo usado em uma etapa HTTP de automação ativa
- **THEN** a exclusão é recusada com 409 citando a automação
