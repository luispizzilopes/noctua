---
tipo: adr
numero: 3
status: aceita
tags: [adr]
---
# ADR-03 — SQLite local em vez de PostgreSQL e Redis

> [!info] Status: aceita

## Contexto
O Kerdos usa PostgreSQL e Redis porque é um serviço hospedado. O Noctua roda na máquina de cada pessoa e precisa instalar sem dependências.

## Decisão
EF Core com SQLite em `~/.noctua/noctua.db`; logs em arquivos `.jsonl`; cache em `IMemoryCache`; fila em `Channel<T>` reconstruída do banco ao iniciar.

## Consequências
- Instalação de um só binário.
- Uma única instância por pasta de dados (sem escala horizontal — não é necessária).
- Concorrência de escrita limitada do SQLite; mitigada com WAL e poucos escritores (worker + API).
