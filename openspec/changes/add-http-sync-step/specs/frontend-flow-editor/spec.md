## ADDED Requirements

### Requirement: Etapa HTTP no editor de fluxo
A interface SHALL oferecer o tipo HTTP no editor de fluxo, ocultando para ele perfil de modelo, espaço de trabalho e permissões, e SHALL mostrar o editor de requisição com método, URL, abas Headers, Params e Body, seletor de segredos por nome, critério de sucesso, limites, nova tentativa, campos de retorno e o botão "Testar requisição" (RN-H02, RN-H14).

#### Scenario: Escolher o tipo
- **WHEN** o usuário escolhe o tipo HTTP em uma etapa
- **THEN** o painel mostra o editor de requisição e não mostra perfil de modelo, espaço de trabalho nem permissões

#### Scenario: Inserir segredo
- **WHEN** o usuário abre o seletor de segredos em um header
- **THEN** a lista mostra só os nomes cadastrados e inserir um deles grava `{segredos.NOME}`, nunca o valor

#### Scenario: Erro de referência
- **WHEN** a API recusa a etapa por referência a campo inexistente
- **THEN** o editor mostra o erro ligado ao campo e à referência, usando `extractApiError`

#### Scenario: Aviso de TLS e de destino
- **WHEN** a validação de TLS está desligada ou o host está fora da allowlist
- **THEN** o painel mostra um aviso visível na etapa
