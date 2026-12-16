---
tipo: adr
numero: 5
status: aceita
tags: [adr]
---
# ADR-05 — Integração via `claude` CLI e não via API

> [!info] Status: aceita

## Contexto
O objetivo é usar a conta do Claude Code do próprio usuário sem o Noctua tocar em credenciais ([[Viabilidade e uso da assinatura]]). O CLI já traz ferramentas (web, arquivos, bash, MCP) e controle de permissões.

## Decisão
Executar `claude -p --output-format stream-json` por um adaptador (`IClaudeCodeRunner`). Chave de API é suportada só porque o próprio CLI a aceita.

## Consequências
- Dependência do formato do stream do CLI → parser isolado e testado com fixtures.
- Nada de OAuth ou tokens da Anthropic no Noctua.
- Outros executores no futuro entram como nova implementação da interface.
