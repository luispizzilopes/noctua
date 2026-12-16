## Why

Com o motor completo, faltam as proteções de longo prazo: não estourar o uso da conta com uma automação descontrolada (RN-L05), mostrar quanto cada automação e modelo consome (RN-L06), não deixar logs e notificações crescerem para sempre (RN-E11, RN-N05) e garantir que a instância esteja rodando nos horários (RN-L07). O painel inicial reúne o que o usuário precisa ver ao abrir o Noctua.

## What Changes

- Orçamento por automação: máximo de execuções por dia e, com chave de API, custo máximo por mês; ao atingir, novas execuções são puladas com motivo até o próximo período e é emitido "orçamento atingido" (RN-L05).
- Painel de consumo por automação e por modelo nos últimos 7 e 30 dias: execuções, duração, tokens e custo estimado (RN-L06).
- `RetentionCleanupJob` (1 h): apaga logs completos, artefatos e sobras de pastas temporárias e worktrees de execuções com mais de 90 dias (configurável), mantendo resumos e resultados finais; apaga notificações com mais de 30 dias, exceto acionáveis não resolvidas (RN-E11, RN-N05).
- Disponibilidade: `scripts/install-service.sh` (launchd no macOS, systemd de usuário no Linux), status indicando se a instância inicia com o sistema e alerta quando não há garantia de execução nos horários (RN-L07).
- Painel inicial: execuções de hoje por estado, aprovações pendentes, falhas recentes, próximas execuções, fila e status do Claude Code.

## Capabilities

### New Capabilities
- `usage-budgets`: orçamento por automação e painel de consumo (RN-L05, RN-L06).
- `data-retention`: retenção e limpeza de logs, artefatos e notificações (RN-E11, RN-N05).
- `instance-availability`: início com o sistema operacional e alertas de disponibilidade (RN-L07).
- `dashboard`: visão geral do estado da instância para a tela inicial.

### Modified Capabilities
(nenhuma)

## Impact

- Application: módulo `Dashboard`; regra de orçamento no `RunAdmissionService`; commands CleanupRetention.
- BackgroundJobs: `RetentionCleanupJob`.
- Scripts: `scripts/install-service.sh` e `scripts/uninstall-service.sh`.
- API: `DashboardController` (`GET /dashboard`, `GET /dashboard/usage`).
- Depende de `add-notifications` (evento de orçamento) e de todas as mudanças do motor.
