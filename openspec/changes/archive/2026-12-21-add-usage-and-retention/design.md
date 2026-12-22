## Context

Consumo por etapa já é gravado (`add-step-execution`), a admissão é centralizada (`add-run-engine`) e as notificações existem (`add-notifications`). Esta mudança fecha o backend da versão inicial.

## Goals / Non-Goals

**Goals:** orçamento aplicado no único ponto de admissão, consultas agregadas eficientes, limpeza segura, serviço do SO.

**Non-Goals:** serviço no Windows; build com frontend embutido (`scripts/build.sh` entra com o frontend).

## Decisions

- **Orçamento no `RunAdmissionService`**, depois da sobreposição: conta execuções não teste e não Puladas com `ScheduledAt` no dia local da automação; custo pelo somatório de `StepRun.CostUsd` no mês local. Evento `BudgetReached` com chave `(automação, período)` para emitir uma vez.
- **Consultas de consumo** com `GROUP BY` sobre `StepRuns` (modelo, automação, dia) e índice por `FinishedAt`. Sem tabela de agregados; volume de uma pessoa.
- **Limpeza** em lotes de 200 execuções por rodada, marcando `LogPurgedAt` no `Run`; arquivos apagados antes de marcar, de modo que falha no meio é retomada na próxima rodada. Sobras de `tmp/` e `worktrees/` sem execução não final correspondente também são removidas (`git worktree prune` no repositório de origem).
- **Serviço**: `install-service.sh` gera `~/Library/LaunchAgents/dev.noctua.plist` (`RunAtLoad`, `KeepAlive`) ou `~/.config/systemd/user/noctua.service` (`Restart=on-failure`, `loginctl enable-linger` opcional, explicado no script). Detecção no status pela existência do arquivo e `launchctl print`/`systemctl --user is-enabled`.
- **Painel** num único `GetDashboardQuery` composto por consultas `AsNoTracking`, reutilizando `GetNextOccurrences` e o status da fila.

## Risks / Trade-offs

- [Contagem diária no fuso da automação diverge do fuso da instância] → regra explícita: período no fuso da automação.
- [Apagar logs pode remover algo que o usuário queria] → retenção configurável e resultado final preservado.

## Migration Plan

Migration `AddRetentionMarkers` adiciona `LogPurgedAt` a `Runs` e índices de consumo em `StepRuns`.
