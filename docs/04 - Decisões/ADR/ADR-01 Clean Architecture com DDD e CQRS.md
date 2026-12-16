---
tipo: adr
numero: 1
status: aceita
tags: [adr]
---
# ADR-01 — Clean Architecture com DDD e CQRS

> [!info] Status: aceita

## Contexto
O Noctua tem regras ricas (estados de execução, cascata, permissões) e o autor já mantém o Kerdos com essa base.

## Decisão
Repetir a arquitetura do Kerdos: projetos `ExtendFile.Noctua.*` em camadas Domain → Application → Infrastructure → Presentation, DDD tático, CQRS via MediatR e handlers finos delegando a UseCases.

## Consequências
- Regras testáveis sem banco nem CLI.
- Muitos arquivos por operação, já conhecidos do Kerdos.
- Jobs reaproveitam os mesmos commands da API.
