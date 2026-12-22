## 1. Domínio

- [x] 1.1 `ResumeOrigin` e marca `Reused`/`ReusedFromRunId` no `StepRun`; verificar com testes de igualdade e imutabilidade da cópia
- [x] 1.2 `Run.CreateResumed` com cálculo do caminho percorrido, ponto de partida em bloco e recusa de etapa não alcançada; verificar com testes de linear, ramificado, bloco de repetição e "Concluída sem ação"
- [x] 1.3 Gerador de branch com índice de refação; verificar `-r2` e `-r3` sem colisão com a original

## 2. Aplicação

- [x] 2.1 `GetResumeOptionsQuery` com etapas elegíveis, data da saída e efeitos externos já feitos; verificar com execução que abriu PR
- [x] 2.2 `ResumeRunCommand` com `CommandValidator` (estado final, etapa elegível, ajustes) substituindo o alcance da reexecução atual; verificar 409 em execução ativa e 400 em etapa fora do caminho
- [x] 2.3 Aplicar sobrescrita de instrução só na etapa de partida e de variáveis na nova execução; verificar que a automação e suas versões não mudam
- [x] 2.4 Garantir que etapas reutilizadas não chamam o `IClaudeCodeRunner` nem registram consumo; verificar com CLI falso e contador de chamadas

## 3. Persistência e API

- [x] 3.1 Migration `AddRunResume`; verificar em SQLite real com execuções antigas
- [x] 3.2 Rotas `GET /runs/{id}/resume-options` e `POST /runs/{id}/resume`, mantendo a rota de reexecução como atalho; verificar no Swagger

## 4. Frontend

- [x] 4.1 Botão "Reexecutar daqui" por etapa no detalhe da execução, desabilitado para etapas fora do caminho; verificar com execução ramificada
- [x] 4.2 Diálogo com ajustes (instrução e variáveis), data das saídas reaproveitadas e efeitos externos já feitos; verificar `extractApiError` em cada falha
- [x] 4.3 Indicar etapas reutilizadas e a execução de origem no detalhe; verificar o link para a original

## 5. Documentação e ponta a ponta

- [x] 5.1 Ampliar RN-E08 e registrar RN-E12 a RN-E14 em `Execuções e retorno.md`, e a decisão no `Registro de decisões`
- [x] 5.2 Teste ponta a ponta com CLI falso: Pesquisa → Plano → PR, retomar de Plano com instrução ajustada; verificar zero chamadas para a Pesquisa e branch `-r2`
