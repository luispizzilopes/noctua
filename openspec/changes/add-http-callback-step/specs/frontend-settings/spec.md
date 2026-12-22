## ADDED Requirements

### Requirement: URL pública do callback nas configurações
A interface SHALL permitir informar, editar e remover a URL pública base em Configurações, com validação do formato, texto de ajuda sobre túneis (sem o Noctua gerenciar nenhum) e o aviso de que só a rota de callback fica acessível por esse endereço (RN-H37).

#### Scenario: Salvar
- **WHEN** o usuário informa `https://abc.ngrok.app` e salva
- **THEN** a tela confirma e mostra um exemplo de endereço de callback

#### Scenario: Formato inválido
- **WHEN** o usuário informa um endereço com caminho
- **THEN** a tela mostra o erro da API no campo, usando `extractApiError`
