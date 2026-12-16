## 1. Cálculo de ocorrências

- [ ] 1.1 `ScheduleCalculator` para intervalo (janela e dias), horários fixos (semana/mês), data única e cron com `Cronos`; verificar com testes por tipo
- [ ] 1.2 Regras de horário de verão (inexistente → próximo válido; repetido → uma vez); verificar com testes em `America/Sao_Paulo` histórico e `Europe/Lisbon`
- [ ] 1.3 Vigência (início, fim, máximo) e desativação da data única; verificar com testes de Domain

## 2. Disparo

- [ ] 2.1 Estado do gatilho e migration `AddTriggerState`, inicializando `LastEvaluatedAt` na ativação; verificar em SQLite real
- [ ] 2.2 `EnqueueDueRunsCommand` admitindo via `RunAdmissionService` e avançando `LastEvaluatedAt` na mesma transação; verificar com `FakeClock` que dois ticks não duplicam
- [ ] 2.3 Incluir o comando no tick do `SchedulerJob` após `WakeWaitingRunsCommand`; verificar com teste de integração

## 3. Execuções perdidas

- [ ] 3.1 Políticas ignorar / uma vez / todas (limite 10) e marcação "atrasada" (> 2 min); verificar com `FakeClock` simulando máquina desligada
- [ ] 3.2 Contador de perdas seguidas e evento `MissedRunsDetected` na terceira; verificar zeragem quando dispara no horário

## 4. Encadeamento e consulta

- [ ] 4.1 EventHandler de `RunFinished` para gatilhos encadeados com condição e variáveis `origem.*`; verificar que execução de teste não encadeia e condição falsa não admite
- [ ] 4.2 `GetNextOccurrencesQuery` (5 próximas, todos os gatilhos, fuso) e rota `GET /automations/{id}/next-occurrences`; verificar com teste de integração
