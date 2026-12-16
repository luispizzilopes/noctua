## 1. Domínio

- [ ] 1.1 Criar agregado `InstanceSettings` com `Limits`, `QuietHours`, `DailyDigest`, `Retention` e validação de faixas retornando `SettingsErrors.*`; verificar com testes de Domain para cada faixa
- [ ] 1.2 Criar entidade `AccessToken` (hash, criado em, revogado em) e `AccessTokenErrors`; verificar com teste de geração e revogação
- [ ] 1.3 Declarar `IInstanceSettingsRepository` e `IAccessTokenRepository`; verificar compilação do Domain sem dependências externas

## 2. Persistência

- [ ] 2.1 Configurações EF e migration `AddInstanceAccessAndSettings` com a linha padrão de `InstanceSettings`; verificar em SQLite real que os padrões são criados
- [ ] 2.2 Repositórios e cache de settings invalidado no commit; verificar com teste de integração que uma edição é lida em seguida

## 3. Casos de uso

- [ ] 3.1 `SetupInstanceCommand`/`UseCase` (gera token, guarda hash, define fuso do SO); verificar que a segunda chamada retorna 409
- [ ] 3.2 `RotateAccessTokenCommand`/`UseCase` que revoga o anterior e desconecta o hub; verificar que o token antigo passa a receber 401
- [ ] 3.3 `GetSettingsQuery`, `UpdateSettingsCommand` com validator (fuso IANA, faixas) e `GetInstanceStatusQuery`; verificar com testes de integração

## 4. Presentation e segurança

- [ ] 4.1 `LocalTokenAuthenticationHandler` e política global autenticada; verificar 401 sem token e 200 com token
- [ ] 4.2 Leitura de `access_token` só em `/hubs`; verificar 401 em `/api/v1/...?access_token=`
- [ ] 4.3 `HostGuardMiddleware` e CORS fechado; verificar 400 com `Host` forjado e ausência de `Access-Control-Allow-Origin`
- [ ] 4.4 Checagem de `Origin` no `setup`; verificar 403 com origem externa
- [ ] 4.5 Argumento `--reset-token`; verificar em teste de integração que apaga o hash e mantém os demais dados
- [ ] 4.6 `InstanceController` e `SettingsController` com Swagger documentando o esquema Bearer; verificar no Swagger local
