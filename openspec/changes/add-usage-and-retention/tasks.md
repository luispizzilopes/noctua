## 1. Orçamento

- [ ] 1.1 Regra de máximo diário e custo mensal no `RunAdmissionService` (fuso da automação, teste e Pulada não contam, custo ignorado com conta do Claude Code); verificar com testes usando `FakeClock`
- [ ] 1.2 Evento `BudgetReached` uma vez por período e notificação de prioridade baixa; verificar com teste de integração de três disparos

## 2. Consumo e painel

- [ ] 2.1 `GetUsageQuery` (7/30 dias, por automação e por modelo) e índices; verificar com dados semeados em SQLite real
- [ ] 2.2 `GetDashboardQuery` e `DashboardController`; verificar com teste de integração do cenário da manhã e da fila pausada

## 3. Retenção

- [ ] 3.1 `CleanupRetentionCommand` (logs, artefatos, sobras de tmp e worktrees, notificações exceto acionáveis pendentes, nunca execuções não finais) com `LogPurgedAt`; verificar com `FakeClock` e pasta de dados temporária
- [ ] 3.2 `RetentionCleanupJob` (1 h) e resposta "log expirado" em `GET /runs/{id}/log`; verificar com teste de integração
- [ ] 3.3 Migration `AddRetentionMarkers`; verificar em SQLite real

## 4. Disponibilidade

- [ ] 4.1 `scripts/install-service.sh` e `uninstall-service.sh` para launchd e systemd de usuário; verificar manualmente no macOS e com `systemd-analyze verify` no Linux
- [ ] 4.2 Detecção de serviço e alerta no status da instância; verificar com teste do detector usando arquivos falsos
