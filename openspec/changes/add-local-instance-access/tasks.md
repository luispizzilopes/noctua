## 1. Domínio

- [x] 1.1 Criar agregado `InstanceSettings` com `Limits`, `QuietHours`, `DailyDigest`, `Retention` e validação de faixas retornando `SettingsErrors.*`; verificar com testes de Domain para cada faixa
- [x] 1.2 Criar entidade `AccessToken` (hash, criado em, revogado em) e `AccessTokenErrors`; verificar com teste de geração e revogação
- [x] 1.3 Declarar `IInstanceSettingsRepository` e `IAccessTokenRepository`; verificar compilação do Domain sem dependências externas

## 2. Persistência

- [x] 2.1 Configurações EF e migration `AddInstanceAccessAndSettings` com a linha padrão de `InstanceSettings`; verificar em SQLite real que os padrões são criados
- [x] 2.2 Repositórios e cache de settings invalidado no commit; verificar com teste de integração que uma edição é lida em seguida

## 3. Casos de uso

- [x] 3.1 `SetupInstanceCommand`/`UseCase` (gera token, guarda hash, define fuso do SO); verificar que a segunda chamada retorna 409
- [x] 3.2 `RotateAccessTokenCommand`/`UseCase` que revoga o anterior e desconecta o hub; verificar que o token antigo passa a receber 401
- [x] 3.3 `GetSettingsQuery`, `UpdateSettingsCommand` com validator (fuso IANA, faixas) e `GetInstanceStatusQuery`; verificar com testes de integração

## 4. Presentation e segurança

- [x] 4.1 `LocalTokenAuthenticationHandler` e política global autenticada; verificar 401 sem token e 200 com token
- [x] 4.2 Leitura de `access_token` só em `/hubs`; verificar 401 em `/api/v1/...?access_token=`
- [x] 4.3 `HostGuardMiddleware` e CORS fechado; verificar 400 com `Host` forjado e ausência de `Access-Control-Allow-Origin`
- [x] 4.4 Checagem de `Origin` no `setup`; verificar 403 com origem externa
- [x] 4.5 Argumento `--reset-token`; verificar em teste de integração que apaga o hash e mantém os demais dados
- [x] 4.6 `InstanceController` e `SettingsController` com Swagger documentando o esquema Bearer; verificar no Swagger local
