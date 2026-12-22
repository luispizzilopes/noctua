## ADDED Requirements

### Requirement: Etapa de polling como efeito externo
O sistema SHALL tratar a etapa HTTP com polling como etapa com efeito externo, recusando "seguir automaticamente" quando ela for o destino, e SHALL mostrar no resumo de efeitos o método e o host da requisição inicial e da consulta, o intervalo e o prazo (RN-H16, RN-S27, RN-S29).

#### Scenario: Resumo de efeitos
- **WHEN** uma aprovação pendente libera uma etapa de polling com consulta `GET https://api.exemplo.com/jobs/...` a cada 30 s por até 1 h
- **THEN** o resumo mostra o host, o método, o intervalo e o prazo

#### Scenario: Seguir automaticamente bloqueado
- **WHEN** o usuário configura "seguir automaticamente" para uma etapa de polling
- **THEN** salvar é recusado com 400 explicando que a etapa tem efeito externo
