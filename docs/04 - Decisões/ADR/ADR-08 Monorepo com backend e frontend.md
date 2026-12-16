---
tipo: adr
numero: 8
status: aceita
tags: [adr]
---
# ADR-08 — Monorepo com backend e frontend

> [!info] Status: aceita

## Contexto
No Kerdos cada projeto tem seu próprio repositório. O Noctua é open source e distribuído como um artefato único.

## Decisão
Um repositório `noctua/` com `noctua-backend/`, `noctua-frontend/`, `docs/`, `prototipo/`, `openspec/` e `scripts/`.

## Consequências
- Mudanças de ponta a ponta em um PR; CI única.
- Contribuidores clonam um repositório só.
