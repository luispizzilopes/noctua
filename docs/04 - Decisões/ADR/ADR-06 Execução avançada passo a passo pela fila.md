---
tipo: adr
numero: 6
status: aceita
tags: [adr]
---
# ADR-06 — Execução avançada passo a passo pela fila

> [!info] Status: aceita

## Contexto
Execuções podem esperar horas (aprovação, "começar às 02:00"), o processo pode reiniciar no meio e o usuário pode cancelar.

## Decisão
O `Run` é uma máquina de estados persistida. Cada `AdvanceRunCommand` executa **um** passo e devolve o `Run` à fila ou o estaciona. O `SchedulerJob` reenfileira execuções em espera quando o horário chega.

## Consequências
- Reinício seguro (RN-L08) e cancelamento entre passos.
- Mais escritas no banco; aceitável no volume de uma pessoa.
