## ADDED Requirements

### Requirement: Espera com motivo "chamada"
O sistema SHALL manter no estado Aguardando a execução cuja etapa espera um callback, com o motivo "chamada" e o prazo, SHALL liberar a vaga de concorrência durante a espera e SHALL encerrar por vencimento, em até 30 segundos após o prazo, as esperas não atendidas (RN-H32).

#### Scenario: Vencimento
- **WHEN** o prazo de uma espera vence às 10:00:00 sem callback
- **THEN** a ação ao vencer é aplicada até 10:00:30

### Requirement: Recuperação de esperas de callback
O sistema SHALL, ao iniciar, manter as esperas de callback no estado Aguardando, com o mesmo token, sem reenviar a requisição inicial, e aplicar de imediato a ação ao vencer às que expiraram enquanto estava fora (RN-L08, RN-H31).

#### Scenario: Expirou com a instância desligada
- **WHEN** o prazo vence durante o desligamento
- **THEN** a ação ao vencer é aplicada logo após o início

### Requirement: Retomada pelo callback
O sistema SHALL devolver a execução à fila, em um único commit, ao consumir o token, e SHALL manter a execução fora de qualquer outra transição enquanto o consumo acontece (RN-H38).

#### Scenario: Cancelamento simultâneo
- **WHEN** o usuário cancela a execução no instante em que o callback chega
- **THEN** exatamente um dos dois prevalece e o estado final é consistente
