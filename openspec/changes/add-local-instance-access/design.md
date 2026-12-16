## Context

A base (`setup-backend-foundation`) já escuta só em loopback. Falta autenticar quem chama e guardar configurações globais. Ver `docs/06 - Arquitetura/Segurança da Instância Local.md`. O padrão do token é o PAT `kdp_` do Kerdos, aqui `nct_`.

## Goals / Non-Goals

**Goals:** token local de ponta a ponta, Host guard, configurações da instância como agregado único.

**Non-Goals:** status do Claude Code (em `add-claude-code-runner`), status da fila (em `add-run-engine`), múltiplos usuários ou papéis.

## Decisions

- **Token**: 32 bytes de `RandomNumberGenerator` em base64url com prefixo `nct_`. Guardado como SHA-256 (não precisa de salt lento: entropia alta). Comparação em tempo constante. Alternativa (Data Protection para guardar cifrado) descartada: não há motivo para recuperar o token.
- **Configuração inicial**: `POST /api/v1/instance/setup` anônimo, só aceito quando não existe hash e com `Origin` ausente ou igual ao host local. Reduz o risco de outro site "tomar" a instância antes do usuário. Além disso o Host guard já bloqueia rebinding.
- **Redefinição**: argumento de linha de comando `--reset-token` no executável (`ExtendFile.Noctua.Presentation --reset-token`) que apaga o hash e encerra. Só quem tem acesso ao shell da máquina consegue.
- **Autenticação**: `AuthenticationHandler` próprio com esquema `LocalToken`; política padrão `RequireAuthenticatedUser` em todos os controllers; `[AllowAnonymous]` só em `setup` e `status/public` (indica apenas se a configuração inicial já foi feita).
- **Hub**: `OnMessageReceived` lê `access_token` somente quando `Path` começa com `/hubs`. Na rotação do token, `IRealtimeNotifier` desconecta conexões abertas (`Context.Abort` por grupo "autenticados").
- **InstanceSettings**: agregado singleton (Id fixo) com value objects `Limits`, `QuietHours`, `DailyDigest`, `Retention`. Os módulos seguintes leem por `IInstanceSettingsRepository` com cache em `IMemoryCache` invalidado no commit.
- **Fuso**: `TimeZoneInfo.FindSystemTimeZoneById` com IDs IANA (suportados no .NET em macOS/Linux; no Windows via ICU).

## Risks / Trade-offs

- [Site malicioso chama `setup` antes do usuário na primeira execução] → checagem de `Origin` + janela curta (o instalador abre a interface logo após iniciar) + redefinição por CLI.
- [Token em `localStorage` acessível a extensões do navegador] → aceito; a ameaça principal é outro site, e o token é rotacionável.

## Migration Plan

Migration `AddInstanceAccessAndSettings` cria `InstanceSettings` (uma linha com padrões) e `AccessTokens`.
