## ADDED Requirements

### Requirement: Etapa com callback no editor de fluxo
A interface SHALL oferecer o tipo HTTP com callback, reutilizando o editor de requisição, e SHALL mostrar prazo, ação ao vencer, número de prorrogações, validação do remetente (segredo por nome), condição de falha e o endereço de callback de exemplo com botão copiar, avisando quando nenhum marcador do callback for usado e quando a URL pública não estiver configurada (RN-H29 a RN-H37).

#### Scenario: Escolher o tipo
- **WHEN** o usuário escolhe HTTP com callback
- **THEN** o painel mostra a requisição, o prazo, a validação do remetente e a condição de falha, e oculta modelo, espaço de trabalho e permissões

#### Scenario: Sem URL pública
- **WHEN** a URL pública base não está configurada
- **THEN** o painel avisa que serviços externos não alcançam o endereço local e sugere o polling

#### Scenario: Prazo total em repetição
- **WHEN** a etapa está dentro de uma repetição por item
- **THEN** o editor mostra o prazo total máximo (itens × prazo)
