## Why

A API local roda na máquina do usuário e pode alterar arquivos e repositórios por meio do Claude Code; qualquer site aberto no navegador consegue enviar requisições para `localhost`. RN-P09 exige que interface e API só aceitem a própria máquina e um token de acesso local. Além disso, várias regras dependem de configurações da instância (fuso RN-G01, limites padrão, horário de silêncio, resumo diário) que precisam existir antes dos módulos de negócio.

## What Changes

- Token de acesso local `nct_...`: gerado na configuração inicial, mostrado uma única vez, guardado só como hash; "gerar novo" invalida o anterior; redefinição pela linha de comando quando perdido.
- Autenticação obrigatória em `/api/v1/**` por `Authorization: Bearer nct_...` e em `/hubs/**` por `access_token` na query.
- `HostGuardMiddleware` contra DNS rebinding (aceita apenas `127.0.0.1:15000` e `localhost:15000`) e CORS fechado.
- Agregado `InstanceSettings` com fuso horário, limites padrão (tabela de [[Limites e concorrência]]), horário de silêncio, resumo diário e retenções, com leitura e edição pela API.
- Endpoint de status da instância (versão, pasta de dados, fuso), que as próximas mudanças ampliam com o status do Claude Code e da fila.

## Capabilities

### New Capabilities
- `instance-access`: configuração inicial, token local, autenticação da API e do hub, proteção contra acesso de outras origens (RN-P09).
- `instance-settings`: configurações globais da instância e seus valores padrão (RN-G01, RN-G03, RN-L01, RN-E06, RN-E07, RN-S09, RN-S18, RN-S25, RN-E11, RN-N05, RN-N08, RN-N12).

### Modified Capabilities
(nenhuma)

## Impact

- Presentation: `LocalTokenAuthenticationHandler`, `HostGuardMiddleware`, `InstanceController`, `SettingsController`.
- Domain/Application: módulos `Settings` e `Instance`.
- Migration `AddInstanceAccessAndSettings`.
- Depende de `setup-backend-foundation`.
