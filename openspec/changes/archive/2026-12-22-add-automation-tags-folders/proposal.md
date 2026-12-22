## Why

Etiquetas livres já existem (RN-A04) e filtram a lista de automações e o histórico, mas são só texto digitado: sem autocomplete, grafias diferentes viram etiquetas diferentes ("kerdos", "Kerdos") e não há como renomear ou mesclar. Passadas algumas dezenas de automações, a lista plana também deixa de ser navegável, e agir em várias de uma vez (pausar tudo do Kerdos) exige abrir uma por uma.

## What Changes

- **Pastas** hierárquicas (até 3 níveis) para organizar automações; cada automação fica em no máximo uma pasta ou na raiz.
- **Cadastro de etiquetas**: normalização (sem diferenciar maiúsculas), autocomplete, cor opcional, renomear, mesclar e ver quantas automações usam cada uma.
- **Ações em lote** sobre uma seleção, uma pasta ou uma etiqueta: ativar, pausar, mover de pasta e etiquetar.
- Filtro por pasta na lista de automações e no histórico de execuções (junto do filtro por etiqueta, RN-E10).
- Pastas e etiquetas entram na exportação e importação de automações (RN-A12 a RN-A16), sem criar pastas além do necessário.
- Excluir uma pasta nunca exclui automações: elas sobem para a pasta pai.

## Capabilities

### New Capabilities
- `automation-organization`: pastas, cadastro de etiquetas, ações em lote e filtros por pasta e etiqueta.

### Modified Capabilities
(nenhuma; estende `automations`, ainda não arquivado, por isso os requisitos entram como `ADDED`)

## Impact

- Regras: amplia RN-A04 e acrescenta RN-A17 a RN-A22 em `docs/02 - Regras de negócio/Automações.md`.
- Domain: agregado `Folder`; `Tag` com identidade; `Automation` ganha `FolderId?`.
- Application: commands de pasta, etiqueta e lote; filtros na `ListAutomationsQuery` e `ListRunsQuery`.
- API: rotas `/folders`, `/tags` e `/automations/bulk`.
- Frontend: árvore de pastas na lista, seletor de etiquetas com autocomplete, barra de ações em lote e gestão de etiquetas em Configurações.
- Depende de `add-automation-authoring`, `add-automation-import-export`, `add-run-engine` e `add-frontend`.

## Premissas

- Pastas e etiquetas não afetam execução, gatilhos nem permissões; são só organização.
- Ativar em lote respeita a validação de ativação de cada automação (RN-A05) e informa as que falharam.
