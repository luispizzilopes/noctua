---
tipo: arquitetura
tags: [noctua, arquitetura, erros]
---
# Tratamento de Erros

Mesmo padrão do Kerdos ([[ADR-02 ErrorOr em vez de exceções]]):

- Regras de negócio violadas retornam `ErrorOr` (`Error.Validation`, `Error.NotFound`, `Error.Conflict`). Nunca exceção.
- Códigos de erro em constantes por módulo (ex.: `AutomationErrors.InvalidForActivation`, `RunErrors.InvalidTransition`), mensagens em português.
- Controllers convertem com `.ToActionResult(this)`.
- `ErrorMiddleware` captura exceções inesperadas e responde 500 com `ProblemDetails`.
- Erros **dentro de uma execução** (CLI falhou, timeout, retorno inválido) não são erros HTTP: viram estado do `Run`/`StepRun` com `FailureKind` (`Temporary`, `Configuration`, `Timeout`, `InvalidOutput`, `Blocked`).
- No frontend, `extractApiError(err)` em todo `catch`.
