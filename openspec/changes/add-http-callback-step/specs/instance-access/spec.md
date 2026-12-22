## ADDED Requirements

### Requirement: Exceção da rota de callback
O sistema SHALL tornar a rota `/api/v1/callbacks/{token}` a **única** rota fora do token Bearer, validada pelo token da espera, e SHALL garantir que ela não permita emitir token de sessão, ler dados da instância ou chamar qualquer outra rota (RN-H36, RN-P09).

#### Scenario: Rota isolada
- **WHEN** uma chamada vai para `/api/v1/instance/session` com o `Host` público e sem Bearer
- **THEN** a resposta é recusada e nenhum token é emitido

#### Scenario: Só o callback
- **WHEN** a lista de rotas anônimas é inspecionada
- **THEN** ela contém apenas as rotas de configuração inicial e de sessão já existentes e a do callback

### Requirement: Host público só no callback
O sistema SHALL aceitar o `Host` da URL pública base **somente** na rota de callback, mantendo `127.0.0.1`, `localhost` e `noctua.internal` como únicos hosts aceitos em todas as demais rotas, no hub e na interface (RN-H36, RN-P09).

#### Scenario: Host público no callback
- **WHEN** a URL pública é `https://abc.ngrok.app` e a chamada ao callback traz `Host: abc.ngrok.app`
- **THEN** a chamada é processada

#### Scenario: Host público em outra rota
- **WHEN** a mesma `Host: abc.ngrok.app` chega a `/api/v1/automations`
- **THEN** a resposta é a recusa de `Host` não permitido

#### Scenario: Host desconhecido no callback
- **WHEN** o callback chega com um `Host` que não é o local nem o público configurado
- **THEN** a resposta é a recusa de `Host` não permitido
