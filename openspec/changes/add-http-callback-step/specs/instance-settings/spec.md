## ADDED Requirements

### Requirement: URL pública base
O sistema SHALL permitir configurar uma URL pública base (esquema, host e porta opcional, sem caminho, consulta nem credenciais; `https` obrigatório, salvo `http` para host local) usada para montar `{callback.url}`, e SHALL, sem ela, montar o endereço local e avisar que serviços externos não o alcançam (RN-H37).

#### Scenario: URL válida
- **WHEN** o usuário informa `https://abc.ngrok.app`
- **THEN** o callback é montado como `https://abc.ngrok.app/api/v1/callbacks/<token>`

#### Scenario: URL com caminho
- **WHEN** o usuário informa `https://abc.ngrok.app/noctua`
- **THEN** a resposta é 400 informando que só esquema, host e porta são aceitos

#### Scenario: Sem URL pública
- **WHEN** a URL pública não está configurada
- **THEN** `{callback.url}` usa o endereço local e o editor avisa que serviços externos não o alcançam e recomenda o polling

### Requirement: Limites do callback
O sistema SHALL tornar configuráveis, dentro de faixas seguras, o prazo padrão e máximo da espera, o limite de corpo (padrão 1 MB, até 5 MB) e os limites de chamadas por token e por origem (RN-H36, RN-H32).

#### Scenario: Corpo acima da faixa
- **WHEN** o usuário configura limite de corpo de 50 MB
- **THEN** a resposta é 400 informando o máximo de 5 MB
