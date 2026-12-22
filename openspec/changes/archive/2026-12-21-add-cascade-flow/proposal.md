## Why

O valor do Noctua está na cascata: "Pesquisa → se relevante, Plano → aprovação → um PR por feature" (Exemplo - Novas features do Kerdos). O motor até aqui só segue etapas em linha reta. Faltam as condições, ramificações, repetição por item, atrasos, horários de início e aprovações manuais com rejeição, que decidem o caminho e o estado final de cada execução (RN-S04 a RN-S10, RN-S14 a RN-S25).

## What Changes

- `NextStepResolver` completo substituindo o linear: avalia as saídas em ordem e segue a primeira verdadeira, com "caso contrário" e encerramento "Concluída sem ação" (RN-S05, RN-S06, RN-S14, RN-S15).
- Avaliadores de condição: por status, por campo do retorno e por pergunta em linguagem natural respondida pelo Claude.
- Atraso e horário de início entre etapas (RN-S07).
- Aprovação manual: execução em "Aguardando aprovação", edição da saída anterior antes de aprovar, rejeição com "encerrar" ou "pedir para refazer" com comentário, limite de refações e histórico de versões da saída (RN-S08, RN-S22 a RN-S25).
- Expiração de aprovações (padrão 24 h) e aviso 1 h antes (RN-S09) pelo `ApprovalExpirationJob`.
- Etapa opcional que falha sem interromper (RN-S10).
- Repetição por item: sub-execuções sequenciais com `{item}`, limite de itens com "não processados", etapas dentro e depois do bloco, falha parcial (RN-S17 a RN-S21).
- Cálculo do estado final: Concluída, Concluída sem ação, Concluída com falhas, Falhou, Rejeitada, Expirada.

## Capabilities

### New Capabilities
- `cascade-flow`: decisão do caminho de uma execução entre etapas — condições, ramificações, repetição, esperas, aprovações e estado final.

### Modified Capabilities
(nenhuma)

## Impact

- Domain: `NextStepResolver` (serviço de domínio), `Approval` e `ItemRun` no agregado `Run`, eventos `ApprovalRequested`, `ApprovalExpiringSoon`, `ApprovalResolved`.
- Application: `Services/Execution/Conditions/*`; commands ApproveStep, RejectStep, ExpireApprovals.
- BackgroundJobs: `ApprovalExpirationJob` (1 min).
- API: rotas de aprovação em `RunController`.
- Depende de `add-step-execution`.
