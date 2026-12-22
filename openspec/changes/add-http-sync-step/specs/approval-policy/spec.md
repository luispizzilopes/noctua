## ADDED Requirements

### Requirement: Etapa HTTP como efeito externo
O sistema SHALL considerar a etapa HTTP como tendo efeito externo, SHALL recusar "seguir automaticamente" quando a etapa de destino for HTTP (conferido ao salvar e ao ativar) e SHALL incluí-la no resumo de efeitos da aprovação com método, host de destino e aviso quando a validação de TLS estiver desligada (RN-H13, RN-S27, RN-S29).

#### Scenario: Resumo de efeitos
- **WHEN** uma aprovação pendente libera uma etapa HTTP `POST https://api.exemplo.com/deploy`
- **THEN** o resumo de efeitos mostra o método `POST` e o host `api.exemplo.com`

#### Scenario: Seguir automaticamente bloqueado
- **WHEN** o usuário configura "seguir automaticamente" em uma ligação cujo destino é uma etapa HTTP
- **THEN** salvar é recusado com 400 explicando que a etapa tem efeito externo

#### Scenario: Etapa de destino trocada por HTTP
- **WHEN** uma automação ativa com "seguir automaticamente" tem a etapa de destino trocada por uma etapa HTTP
- **THEN** salvar é recusado com a mesma explicação
