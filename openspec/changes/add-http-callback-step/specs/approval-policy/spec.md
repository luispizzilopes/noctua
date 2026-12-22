## ADDED Requirements

### Requirement: Etapa com callback como efeito externo
O sistema SHALL tratar a etapa HTTP com callback como etapa com efeito externo, recusando "seguir automaticamente" quando ela for o destino, e SHALL mostrar no resumo de efeitos o método e o host da requisição, o prazo da espera e se a URL pública está configurada (RN-H29, RN-S27, RN-S29).

#### Scenario: Resumo de efeitos
- **WHEN** uma aprovação pendente libera uma etapa com callback `POST https://api.exemplo.com/jobs` com prazo de 24 h
- **THEN** o resumo mostra o host, o método e o prazo

#### Scenario: Seguir automaticamente bloqueado
- **WHEN** o usuário configura "seguir automaticamente" para uma etapa com callback
- **THEN** salvar é recusado com 400
