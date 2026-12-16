---
tipo: adr
numero: 2
status: aceita
tags: [adr]
---
# ADR-02 — ErrorOr em vez de exceções

> [!info] Status: aceita

## Contexto
Mesmo problema do Kerdos: erros de negócio são esperados e precisam virar respostas claras.

## Decisão
`ErrorOr<T>` em todos os UseCases e métodos de agregado que podem falhar. Falhas dentro de uma execução viram estado do `Run`, não exceção.

## Consequências
- Fluxo explícito; `ErrorMiddleware` só para o inesperado.
