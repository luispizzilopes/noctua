## Context

A base (`setup-backend-foundation`) já escuta só em loopback. Falta autenticar quem chama e guardar configurações globais. Ver `docs/06 - Arquitetura/Segurança da Instância Local.md`. O padrão do token é o PAT `kdp_` do Kerdos, aqui `nct_`.

## Goals / Non-Goals

**Goals:** token local de ponta a ponta, Host guard, configurações da instância como agregado único.

**Non-Goals:** status do Claude Code (em `add-claude-code-runner`), status da fila (em `add-run-engine`), múltiplos usuários ou papéis.

## Decisions

- **Token**: 32 bytes de `RandomNumberGenerator` em base64url com prefixo `nct_`. Guardado como SHA-256 (não precisa de salt lento: entropia alta). Comparação em tempo constante. Alternativa (Data Protection para guardar cifrado) descartada: não há motivo para recuperar o token.
- **Configuração inicial**: `POST /api/v1/instance/setup` anônimo, só aceito quando não existe token ativo e com `Origin` ausente ou local. "Local" significa host `127.0.0.1` ou `localhost` em **qualquer porta** (o Vite de desenvolvimento roda em outra porta); um site externo nunca consegue um `Origin` assim. Duas configurações simultâneas são desempatadas pela versão do `InstanceSettings`, que o setup sempre altera (`SetupCompletedAtUtc`): a perdedora é repetida, encontra o token e responde 409.
- **Redefinição**: argumento `--reset-token` (`ExtendFile.Noctua.Presentation --reset-token`) que **apaga** as linhas de `AccessTokens` e encerra, sem subir o servidor. Como a validação consulta o banco a cada requisição, vale na hora numa instância já rodando; não exige reinício. Só quem tem acesso ao shell da máquina consegue. O fuso do SO só é adotado na primeira configuração, para a redefinição não desfazer o fuso escolhido.
- **Autenticação**: `AuthenticationHandler` próprio com esquema `LocalToken`, que consulta o token pelo MediatR (`ValidateAccessTokenQuery`); `AuthorizeFilter` global em todos os controllers; `[AllowAnonymous]` só em `setup` e `status/public` (indica apenas se a configuração inicial já foi feita). Rotas desconhecidas de `/api` e `/hubs` também exigem token. Consequência: `GET /instance/health`, que a fundação deixou aberto, passa a exigir token.
- **Hub**: o handler lê `access_token` da query somente quando o caminho começa com `/hubs`. Na rotação, `AccessToken.Revoke` levanta `AccessTokenRevoked` e um EventHandler pede a `IRealtimeNotifier.DisconnectAllAsync`; o hub guarda o `HubCallerContext` de cada conexão (`HubConnectionTracker`) porque só ele consegue abortá-la.
- **InstanceSettings**: agregado singleton (Id fixo) com os value objects `Limits`, `Retention`, `QuietHours` e `DailyDigest`, mapeados como **complex properties** (colunas na própria tabela). Owned types não servem: alterar só um value object deixaria o agregado `Unchanged` e a versão otimista não somaria. A linha padrão é inserida pela migration (`HasData` não cobre complex properties) e `GetAsync` recria a linha se ela sumir.
- **Leitura em cache**: `IInstanceSettingsRepository.GetSnapshotAsync` devolve um `InstanceSettingsSnapshot` imutável (não o agregado) guardado em `IMemoryCache`. `InstanceSettingsUpdated`, publicado depois do commit, invalida o cache; a expiração de 5 min é só rede de segurança.
- **Destino do resumo diário**: guarda `DestinationKind` (`Board` ou `TodoList`) e `DestinationId`, os dois ou nenhum. A existência do destino é checada por quem o entrega (`add-result-delivery`/`add-notifications`), já que quadros e listas ainda não existem.
- **Horários na API**: `TimeOnly` como `"HH:mm"` (aceita `"HH:mm:ss"`).
- **Host guard**: aceita `127.0.0.1:<porta>` e `localhost:<porta>` com a porta configurada em `Noctua:Port`. No Vite, o proxy precisa de `changeOrigin: true`, senão o `Host` chega como `localhost:5173` e é recusado.
- **Fuso**: `TimeZoneInfo.FindSystemTimeZoneById` com IDs IANA (suportados no .NET em macOS/Linux; no Windows via ICU).

## Risks / Trade-offs

- [Site malicioso chama `setup` antes do usuário na primeira execução] → checagem de `Origin` + janela curta (o instalador abre a interface logo após iniciar) + redefinição por CLI.
- [Token em `localStorage` acessível a extensões do navegador] → aceito; a ameaça principal é outro site, e o token é rotacionável.

## Migration Plan

Migration `AddInstanceAccessAndSettings` cria `InstanceSettings` (uma linha com padrões) e `AccessTokens`.
