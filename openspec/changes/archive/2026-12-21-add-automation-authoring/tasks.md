## 1. Value objects e catálogo

- [x] 1.1 VOs `Instruction`, `Variable`, `PermissionSet`, `OutputSchema`, `RepeatSettings`, `Condition` (Status, Field, NaturalLanguage, Otherwise), `LinkTiming` (atraso ou horário), `DestinationRef`, `Schedule` por tipo de gatilho; verificar com testes de Domain de construção e validação
- [x] 1.2 `ActionTypeCatalog` com os sete tipos (permissões, retorno, tempo máximo, exige repositório); verificar com teste da tabela de padrões
- [x] 1.3 Constantes `Defaults` (máx. 50 etapas, nomes dos modelos prontos) e `AutomationErrors`; verificar compilação

## 2. Agregado e serviços de domínio

- [x] 2.1 Agregado `Automation` com `Step`, `StepLink`, `Trigger`, configurações de comportamento e estados; verificar com testes de transição (Pausar, Arquivar, Ativar de Suspensa)
- [x] 2.2 `FlowGraphValidator` (etapa inicial única, alcançabilidade, ciclos, caso contrário, campos de condição, blocos de repetição); verificar com testes para cada regra e para junção de ramos
- [x] 2.3 `ChainCycleDetector`; verificar com testes de ciclo direto e indireto
- [x] 2.4 Validação de gatilhos (intervalo mínimo, cron, data única futura, vigência, fuso IANA); verificar com testes usando `FakeClock`
- [x] 2.5 `Automation.Activate(ActivationContext)` acumulando todos os erros de RN-A05; verificar com testes cobrindo cada motivo
- [x] 2.6 Versionamento: `AutomationVersion`, snapshot, `EverActivated`, renomear chave atualizando referências; verificar que rascunho nunca ativado não gera versão e que ativa gera

## 3. Persistência

- [x] 3.1 Configurações EF, repositório (`IAutomationRepository`) e migration `AddAutomations`; verificar ida e volta do agregado em SQLite real
- [x] 3.2 Serializador de snapshot com `snapshotSchema: 1` e cálculo de diferenças por identidade estável; verificar com teste de diff (etapa adicionada, alterada, removida)

## 4. Casos de uso e API

- [x] 4.1 Create e Update (documento inteiro, lista de problemas com caminho); verificar com teste de integração retornando múltiplos erros
- [x] 4.2 Activate, Pause, Resume, Archive, Unarchive; verificar transições e 409 em transição inválida
- [x] 4.3 Duplicate, CreateFromTemplate e ListTemplates com os três modelos embutidos; verificar que cada modelo gera Rascunho válido exceto pelas pendências
- [x] 4.4 ListVersions, DiffVersions e RestoreVersion; verificar que restaurar gera nova versão idêntica à escolhida
- [x] 4.5 Delete com confirmação e escolha de manter histórico (soft delete); verificar 400 sem confirmação
- [x] 4.6 List com filtros (estado, etiqueta, texto) e Get; verificar paginação
- [x] 4.7 `AutomationController`; verificar no Swagger

## 5. Integração com cadastros anteriores

- [x] 5.1 Implementações reais de `IWorkspaceUsageChecker`, `ISecretUsageChecker`, `IModelProfileUsageChecker`, `IDestinationUsageChecker`, `IColumnUsageChecker`; verificar com testes de integração que as exclusões protegidas passam a retornar 409
