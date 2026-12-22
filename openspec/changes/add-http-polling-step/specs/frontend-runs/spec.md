## ADDED Requirements

### Requirement: Consultas na tela da execução
A interface SHALL mostrar, na etapa de polling de uma execução, o estado Aguardando com o motivo "consultando", a próxima consulta prevista com contagem regressiva, o prazo restante e a lista das consultas feitas (número, horário, status, duração, resultado e resumo mascarado), atualizada em tempo real, com o botão "Consultar agora" (RN-H24, RN-H25).

#### Scenario: Nova consulta ao vivo
- **WHEN** uma consulta termina enquanto a tela está aberta
- **THEN** a linha aparece na lista sem recarregar a página

#### Scenario: Consultar agora indisponível
- **WHEN** há uma consulta em andamento
- **THEN** o botão "Consultar agora" fica desabilitado

#### Scenario: Histórico agregado
- **WHEN** a etapa já fez mais de 50 consultas
- **THEN** a tela mostra as 50 últimas e o contador "N consultas anteriores"
