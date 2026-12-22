## ADDED Requirements

### Requirement: Espera de callback na tela da execução
A interface SHALL mostrar na etapa com callback o estado Aguardando com o motivo "chamada", o prazo restante, a ação "Prorrogar", o endereço de callback (com o token mascarado, copiável uma vez ao criar) e a ação "Enviar callback manual" com corpo e headers editáveis, atualizando em tempo real quando o callback chegar (RN-H40).

#### Scenario: Enviar callback manual
- **WHEN** o usuário escreve um corpo JSON e confirma
- **THEN** a etapa conclui e o histórico mostra "enviado manualmente por [usuário]"

#### Scenario: Chegada ao vivo
- **WHEN** o callback real chega com a tela aberta
- **THEN** a etapa passa a concluída sem recarregar a página
