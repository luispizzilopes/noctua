## Why

As automações já são declaradas com gatilhos e o motor já executa, mas nada dispara sozinho. O Noctua existe para trabalhar "de madrugada enquanto o usuário dorme": precisa calcular as próximas ocorrências no fuso certo (inclusive horário de verão), disparar na hora, lidar com a máquina desligada e encadear automações (RN-G01 a RN-G07, gatilho encadeado e RN-S11).

## What Changes

- `ScheduleCalculator` para os tipos intervalo (com janela e dias), horários fixos, data única e cron, no fuso da automação ou da instância, com regras de horário de verão (RN-G01).
- Consulta das próximas 5 ocorrências de uma automação (RN-G02).
- `EnqueueDueRunsCommand` no tick de 30 s do `SchedulerJob`: admite execuções para gatilhos vencidos de automações Ativas pela admissão do motor (sobreposição já aplicada lá).
- Vigência dos gatilhos: início, fim, número máximo de execuções; data única se desativa após rodar (RN-G04).
- Execuções perdidas com as políticas ignorar, executar uma vez ao voltar (padrão) e executar todas (limite 10); marcação "atrasada" com horário previsto e real; aviso após 3 perdas seguidas (RN-G05 a RN-G07).
- Gatilho encadeado: ao terminar a automação de origem, avalia a condição opcional e admite a automação encadeada com o resultado da origem disponível em `{origem.*}`.

## Capabilities

### New Capabilities
- `trigger-scheduling`: cálculo de ocorrências, disparo automático, vigência, execuções perdidas e encadeamento entre automações.

### Modified Capabilities
(nenhuma)

## Impact

- Domain: `ScheduleCalculator` (serviço de domínio), estado de gatilho (`LastFiredAt`, `LastEvaluatedAt`, `FireCount`, `ConsecutiveMisses`), evento `MissedRunsDetected`.
- Application: commands EnqueueDueRuns, HandleChainedTriggers (EventHandler de `RunFinished`); query GetNextOccurrences.
- Dependência NuGet: `Cronos` (cron com fuso e horário de verão).
- Depende de `add-run-engine` e `add-cascade-flow` (avaliadores de condição).
