## Why

A automação é o centro do Noctua: um conjunto nomeado de etapas em cascata, com gatilhos e destino (Glossário). Sem o cadastro completo — etapas, ligações com condições, ramificações, repetição, permissões, estados e versionamento — o motor não tem o que agendar nem executar. Esta mudança cobre a **definição** da automação; agendar e executar ficam nas mudanças seguintes.

## What Changes

- Agregado `Automation` com nome único, descrição, etiquetas (RN-A04), variáveis (RN-A03), perfil de modelo, destino padrão e modo de criação de tarefas (RN-K03), colunas de entrada por estado (RN-K08), políticas de horários perdidos (RN-G05) e sobreposição (RN-G08), prioridade (RN-L03), orçamento (RN-L05, só configuração) e prazo de aprovação (RN-S09).
- Etapas (RN-S01 a RN-S03): instrução, tipo de ação com permissões e retorno padrão, perfil de modelo, espaço de trabalho, permissões, tempo máximo (RN-E05), política de nova tentativa (RN-E06), campos de retorno (RN-S12, RN-S13), arquivos de contexto, destino próprio, opcional (RN-S10), repetição por item (RN-S17 a RN-S19), modo "sem restrições" com confirmação dupla (RN-P04).
- Ligações entre etapas com condição, atraso ou horário de início e aprovação manual (RN-S05, RN-S07, RN-S08), saídas ordenadas e "caso contrário" (RN-S14, RN-S15), junção de ramos e bloqueio de laços (RN-S16).
- Definição dos gatilhos (seis tipos) com validação, incluindo intervalo mínimo (RN-G03), limites de vigência (RN-G04) e bloqueio de ciclos entre automações encadeadas (RN-S11). O cálculo e o disparo ficam em `add-trigger-scheduling`.
- Estados Rascunho, Ativa, Pausada, Suspensa por erro e Arquivada, com validação de ativação (RN-A05).
- Versionamento com snapshot, diferenças e restauração (RN-A08 a RN-A10); exclusão com escolha de manter histórico e tarefas (RN-A11).
- Criar do zero, duplicar ou partir de modelo pronto (RN-A02).
- Implementação real dos verificadores de uso de espaço, segredo, perfil, destino e coluna criados nas mudanças anteriores.

## Capabilities

### New Capabilities
- `automations`: cadastro, estados, ativação, versionamento, duplicação, modelos e exclusão de automações.
- `automation-flow`: composição das etapas, ligações, ramificações, repetição, permissões configuradas e definição dos gatilhos.

### Modified Capabilities
(nenhuma — as exclusões protegidas de `workspaces`, `secrets`, `model-profiles`, `boards` e `todo-lists` já estão especificadas; aqui só passam a ter efeito.)

## Impact

- Domain: módulo `Automation` completo (`Automation`, `Step`, `StepLink`, `Trigger`, `AutomationVersion`, `FlowGraphValidator`, `ChainCycleDetector`, `ActionTypeCatalog`).
- Application: `AutomationController` e commands Create, Update, Activate, Pause, Resume, Archive, Delete, Duplicate, CreateFromTemplate, RestoreVersion; queries List, Get, ListVersions, DiffVersions, ListTemplates.
- Migration `AddAutomations`. Depende de `add-workspaces-and-secrets`, `add-model-profiles` e `add-boards-and-todo-lists`.
