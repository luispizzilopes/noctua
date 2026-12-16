---
tipo: adr
numero: 4
status: aceita
tags: [adr]
---
# ADR-04 — Processo único servindo API e frontend

> [!info] Status: aceita

## Contexto
O usuário acessa `127.0.0.1:15000` e espera um app só.

## Decisão
A Presentation serve o build do frontend em `wwwroot` com fallback para a SPA, além da API e do hub. Os jobs rodam no mesmo host.

## Consequências
- Mesma origem: sem CORS em produção.
- Em desenvolvimento, Vite com proxy.
- Um artefato de release por plataforma.
