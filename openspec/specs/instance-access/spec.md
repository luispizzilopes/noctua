# instance-access Specification

## Purpose
Garante que somente o dono da máquina, por meio da interface local com um token gerado na instalação, consiga usar a API e o hub do Noctua (RN-P09).

## Requirements

### Requirement: Configuração inicial gera o token local
O sistema SHALL permitir a configuração inicial apenas enquanto nenhum token existir; ela gera um token no formato `nct_<aleatório>`, devolve-o uma única vez e guarda somente o seu hash.

#### Scenario: Primeira configuração
- **WHEN** a interface pede a configuração inicial numa instância sem token
- **THEN** a resposta traz o token completo e, a partir daí, o banco contém apenas o hash dele

#### Scenario: Configuração repetida
- **WHEN** a configuração inicial é pedida numa instância que já tem token
- **THEN** a resposta é 409 e nenhum token novo é gerado

### Requirement: API exige o token local
O sistema SHALL recusar com 401 toda requisição a `/api/v1` sem `Authorization: Bearer <token>` válido, exceto o status público mínimo e a configuração inicial.

#### Scenario: Sem token
- **WHEN** uma requisição a `/api/v1/automations` chega sem cabeçalho de autorização
- **THEN** a resposta é 401 e nada é executado

#### Scenario: Token válido
- **WHEN** a mesma requisição chega com o token correto
- **THEN** a requisição é processada normalmente

### Requirement: Hub exige o token local
O sistema SHALL aceitar conexões em `/hubs/noctua` apenas com o token válido no parâmetro `access_token`, e SHALL ignorar esse parâmetro fora de `/hubs`.

#### Scenario: Token na query fora do hub
- **WHEN** uma requisição a `/api/v1/runs?access_token=<token válido>` chega sem cabeçalho de autorização
- **THEN** a resposta é 401

### Requirement: Proteção contra DNS rebinding
O sistema SHALL recusar com 400 qualquer requisição cujo cabeçalho `Host` não seja `127.0.0.1:<porta>` ou `localhost:<porta>`.

#### Scenario: Host forjado
- **WHEN** chega uma requisição com `Host: evil.example:15000`
- **THEN** a resposta é 400, mesmo com token válido

### Requirement: Origem cruzada bloqueada
O sistema SHALL não emitir cabeçalhos CORS que liberem outras origens, de modo que páginas de outros sites não consigam ler respostas da API.

#### Scenario: Preflight de outro site
- **WHEN** um navegador envia preflight `OPTIONS` com `Origin: https://site.qualquer`
- **THEN** a resposta não contém `Access-Control-Allow-Origin`

### Requirement: Gerar novo token
O sistema SHALL permitir, com o token atual, gerar um novo token, que é devolvido uma única vez e invalida o anterior imediatamente, incluindo conexões do hub abertas com ele.

#### Scenario: Token antigo após rotação
- **WHEN** o usuário gera um novo token e uma requisição usa o anterior
- **THEN** a resposta é 401

### Requirement: Redefinição local do token perdido
O sistema SHALL oferecer um comando de linha de comando na própria máquina que apaga o token atual, permitindo refazer a configuração inicial sem perder outros dados.

#### Scenario: Token esquecido
- **WHEN** o usuário roda o comando de redefinição e reinicia a instância
- **THEN** a configuração inicial volta a ficar disponível e automações, execuções e quadros continuam intactos

### Requirement: Credenciais da conta Claude nunca tocadas
O sistema SHALL não pedir, ler, guardar nem exibir credenciais da conta Claude em nenhum endpoint, log ou configuração.

#### Scenario: Consulta de configurações
- **WHEN** o usuário consulta configurações e status da instância
- **THEN** nenhuma resposta contém token, cookie ou chave da conta Claude
